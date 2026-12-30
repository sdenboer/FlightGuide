using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Text;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;
using MisakiSharp;

namespace FlightGuide.Speech;

/// <summary>
/// The IPA of a local name from espeak-ng (https://github.com/espeak-ng/espeak-ng, GPL-3), in the name's own language.
/// espeak-ng.dll and espeak-ng-data are in the folder espeak-ng beside the exe (lib\espeak-ng in the repository). Without them the guide still talks; names the guide wrote without
/// IPA are then said the English way. Which words the voice knows in English is asked of its own dictionary (MisakiSharp).
/// </summary>
internal sealed partial class EspeakPronouncer(string folder, ActivityLog log) : IPronouncer
{
    private const int AudioOutputSynchronous = 2;
    private const int CharsUtf8 = 1;
    private const int PhonemesIpa = 0x02;
    private const string Library = "espeak-ng";
    private const string UnknownWord = "\u2753";                        // what the dictionary writes when it would have to guess

    private readonly Lock gate = new();
    private readonly ConcurrentDictionary<(string, string), string?> known = new();
    private readonly Lazy<EnglishG2P> english = new(() => new EnglishG2P(espeakFallback: _ => UnknownWord));
    private bool? started;
    private string voice = "";

    public string? Ipa(string text, string language) => known.GetOrAdd((text, language), key => Phonemes(key.Item1, key.Item2));

    public bool IsEnglishWord(string word)
    {
        lock (gate)
        {
            return !english.Value.Phonemize(word).Item1.Contains(UnknownWord, StringComparison.Ordinal);
        }
    }

    private string? Phonemes(string text, string language)
    {
        lock (gate)
        {
            if (!Start())
            {
                return null;
            }

            try
            {
                if (voice != language)
                {
                    if (espeak_SetVoiceByName(language) != 0)
                    {
                        log.Detail($"espeak has no voice for '{language}'");
                        return null;
                    }

                    voice = language;
                }

                var bytes = Encoding.UTF8.GetBytes(text + "\0");
                var buffer = Marshal.AllocHGlobal(bytes.Length);
                try
                {
                    Marshal.Copy(bytes, 0, buffer, bytes.Length);
                    var pointer = buffer;
                    var clauses = new List<string>();
                    while (pointer != IntPtr.Zero)
                    {
                        var phonemes = Marshal.PtrToStringUTF8(espeak_TextToPhonemes(ref pointer, CharsUtf8, PhonemesIpa));
                        if (!string.IsNullOrWhiteSpace(phonemes))
                        {
                            clauses.Add(phonemes.Trim());
                        }
                    }

                    // espeak marks words it thinks are another language, like "(en)"; the sounds stay, the marks go
                    var ipa = LanguageSwitch().Replace(string.Join(' ', clauses), "").Replace("\n", " ").Trim();
                    return ipa.Length == 0 ? null : ipa;
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            catch (Exception problem)
            {
                log.Detail($"espeak could not read '{text}' ({problem.Message})");
                return null;
            }
        }
    }

    private bool Start()
    {
        if (started is { } done)
        {
            return done;
        }

        try
        {
            var dll = Path.Combine(folder, Library + ".dll");
            NativeLibrary.Load(dll);                                   // loaded once by its full path, so [DllImport] finds this one
            started = espeak_Initialize(AudioOutputSynchronous, 0, folder, 0) > 0;
            log.Write(started == true ? "Tour guide's voice: espeak-ng ready for local names" : "Tour guide's voice: espeak-ng did not start");
        }
        catch (Exception problem)
        {
            started = false;
            log.Write($"Tour guide's voice: espeak-ng is not there ({problem.Message}); names without IPA are said the English way");
            log.Failure("Starting espeak-ng", problem);
        }

        return started == true;
    }

    [GeneratedRegex(@"\([a-z-]+\)")]
    private static partial Regex LanguageSwitch();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int espeak_Initialize(int output, int bufferLength, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, int options);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int espeak_SetVoiceByName([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr espeak_TextToPhonemes(ref IntPtr text, int textMode, int phonemeMode);
}
