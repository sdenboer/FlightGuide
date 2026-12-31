using System.Diagnostics;
using System.Globalization;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;
using Whisper.net.LibraryLoader;
using Whisper.net;

namespace FlightGuide.Speech;

/// <summary>
/// The guide's ears: Whisper (whisper.cpp through Whisper.net), on the CPU or on the graphics card you chose. The model is downloaded the first time
/// into the models folder. A voice detector first cuts out the silence, so Whisper cannot "hear" the hint names in noise.
/// </summary>
internal sealed class WhisperNetTranscriber(ISettingsStore settings, ActivityLog log, string modelsFolder, HttpClient http) : ITranscriber, IDisposable
{
    private const int Threads = 4;
    private const string Language = "en";

    /// <summary>The files that Whisper.net itself downloads, in the version of 31 December 2026, so their checksums stay right.</summary>
    private const string ModelsUrl = "https://huggingface.co/sandrohanea/whisper.net/resolve/8e8e6565fcc16d8c2600df5b685c8e7fb0da2ec0/";

    private static readonly CheckedFile VoiceDetector = new(
        ModelsUrl + "vad/ggml-silero-v6.2.0.bin", 885_098, "2aa269b785eeb53a82983a20501ddf7c1d9c48e33ab63a41391ac6c9f7fb6987");

    private static readonly Dictionary<string, CheckedFile> Models = new()
    {
        ["base.en"] = new(ModelsUrl + "classic/ggml-base.en.bin", 147_964_211, "a03779c86df3323075f5e796cb2ce5029f00ec8869eee3fdfb897afe36c6d002"),
        ["small.en"] = new(ModelsUrl + "classic/ggml-small.en.bin", 487_614_201, "c6138d6d58ecc8322097e0f987c32f1be8bb0a18532a3f88f734d1bbf9c41e5d"),
        ["large-v3-turbo"] = new(
            ModelsUrl + "classic/ggml-large-v3-turbo.bin", 1_624_555_275, "1fc70f774d38eb169993ac391eea357ef47c88757ef72ee5943879b7e8e2bc69"),
    };

    private readonly Lock gate = new();
    private WhisperFactory? factory;
    private WhisperVadFactory? voiceDetector;
    private string loadedModel = "";
    private string loadedDevice = "";

    public bool IsReady => factory is not null && loadedModel == settings.Current.WhisperModel && loadedDevice == settings.Current.WhisperDevice;

    public string? Where { get; private set; }

    public string? Problem { get; private set; }

    public IReadOnlyList<string> GraphicsCards() => VulkanGraphicsCards.Names;

    public void Load()
    {
        lock (gate)
        {
            var model = settings.Current.WhisperModel;
            if (IsReady)
            {
                return;
            }

            var device = settings.Current.WhisperDevice;
            var card = GraphicsCards().ToList().IndexOf(device);
            var usesCard = card >= 0;

            // The first library that loads stays until FlightGuide restarts. Vulkan's can also run on the CPU, so you can switch at any time.
            RuntimeOptions.RuntimeLibraryOrder = [RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu];
            var modelPath = EnsureFile($"ggml-{model}.bin", FileOf(model));
            var vadPath = EnsureFile("silero-vad.bin", VoiceDetector);

            factory?.Dispose();
            factory = WhisperFactory.FromPath(modelPath, new WhisperFactoryOptions { UseGpu = usesCard, GpuDevice = usesCard ? card : 0 });
            voiceDetector ??= WhisperVadFactory.FromPath(vadPath);
            loadedModel = model;
            loadedDevice = device;
            Where = usesCard ? device : "CPU";
            Problem = usesCard || device == GuideSettings.Cpu ? null : $"speech recognition cannot find the graphics card \"{device}\"; using the CPU";
            log.Write($"Speech recognition: Whisper {model} on the {Where}");
        }
    }

    public string Transcribe(float[] audio, string hint)
    {
        Load();
        var speech = OnlySpeech(audio);
        log.Detail($"speech recognition: {Seconds(speech.Length)} of the {Seconds(audio.Length)} is speech");
        if (speech.Length == 0)
        {
            return "";
        }

        var builder = factory!.CreateBuilder().WithLanguage(Language).WithThreads(Threads)
            .WithNoSpeechThreshold((float)settings.Current.NoSpeechThreshold);
        if (hint.Length > 0)
        {
            builder = builder.WithPrompt(hint);
        }

        using var processor = builder.WithGreedySamplingStrategy().Build();
        var started = Stopwatch.StartNew();
        var segments = Task.Run(async () =>
        {
            var found = new List<string>();
            await foreach (var segment in processor.ProcessAsync(speech))
            {
                found.Add(segment.Text.Trim());
            }

            return found;
        }).GetAwaiter().GetResult();
        var said = segments.Where(text => text.Length > 0 && !IsSoundNote(text)).ToList();
        log.Detail(string.Create(
            CultureInfo.InvariantCulture,
            $"speech recognition: Whisper took {started.Elapsed.TotalSeconds:F1} s, wrote {segments.Count} part(s), of which {segments.Count - said.Count} without words"));
        return string.Join(' ', said).Trim();
    }

    public void Dispose()
    {
        factory?.Dispose();
        voiceDetector?.Dispose();
    }

    /// <summary>The parts of the recording where somebody speaks, one after the other.</summary>
    private float[] OnlySpeech(float[] audio)
    {
        using var detector = voiceDetector!.CreateBuilder().Build();
        var speech = new List<float>();
        foreach (var part in detector.DetectSpeech(audio))
        {
            var from = Math.Clamp((int)(part.Start.TotalSeconds * ITranscriber.SampleRate), 0, audio.Length);
            var to = Math.Clamp((int)(part.End.TotalSeconds * ITranscriber.SampleRate), from, audio.Length);
            speech.AddRange(audio.AsSpan(from, to - from).ToArray());
        }

        return [.. speech];
    }

    private static string Seconds(int samples) => string.Create(CultureInfo.InvariantCulture, $"{(double)samples / ITranscriber.SampleRate:F1} s");

    /// <summary>Whisper writes "[BLANK_AUDIO]" or "(music)" for what is not speech.</summary>
    private static bool IsSoundNote(string text) => text.StartsWith('[') && text.EndsWith(']') || text.StartsWith('(') && text.EndsWith(')');

    private static CheckedFile FileOf(string model) =>
        Models.TryGetValue(model, out var file) ? file : throw new InvalidOperationException($"Unknown speech model {model}");

    private string EnsureFile(string name, CheckedFile file) =>
        ModelFile.Ensure(Path.Combine(modelsFolder, "whisper", name), $"{name} (once)", file, new CheckedDownload(http), log);
}
