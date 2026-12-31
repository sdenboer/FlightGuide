using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;
using KokoroSharp;
using KokoroSharp.Core;
using KokoroSharp.Processing;

namespace FlightGuide.Speech;

/// <summary>
/// The guide's voice: Kokoro (through KokoroSharp), on the processor of this PC. The model is downloaded the first time into the models folder.
/// The guide writes local place names with their IPA; <see cref="KokoroSounds"/> fits it to the sounds Kokoro has.
/// When the voice cannot start, the guide falls back to writing the sentences in the log (<see cref="MockTextToSpeech"/>),
/// and the page says why.
/// </summary>
internal sealed class KokoroSharpSpeech : ITextToSpeech, IDisposable
{
    private const string ModelName = "kokoro.onnx";
    private const int Threads = 4;
    private const double PauseAfterSentenceSeconds = 0.3;

    private static readonly CheckedFile Model = new(
        "https://github.com/Lyrcaxis/KokoroSharpBinaries/releases/download/v2.0.0/" + ModelName, 325_508_342,
        "0cfd5e79aab70a3d8c1a57dc639835110ddb32c9f5ff4fdd1f4db202ea43bb05");

    private readonly Lock gate = new();
    private readonly ISettingsStore settings;
    private readonly ActivityLog log;
    private readonly IClock clock;
    private readonly string modelsFolder;
    private readonly HttpClient http;
    private readonly SentenceQueue sentences;
    private readonly SoundPlayer player;
    private readonly MockTextToSpeech fallback;
    private KokoroModel? voice;
    private KokoroSounds? sounds;
    private bool hasFailed;
    private DateTimeOffset? firstSoundAt;

    public KokoroSharpSpeech(ISettingsStore settings, ActivityLog log, IClock clock, string modelsFolder, HttpClient http)
    {
        this.settings = settings;
        this.log = log;
        this.clock = clock;
        this.modelsFolder = modelsFolder;
        this.http = http;
        sentences = new SentenceQueue(MakeSound, Play, log, clock);
        player = new SoundPlayer(() => sentences.SentencesToSay);
        fallback = new MockTextToSpeech(log, clock);
    }

    public bool IsReady => voice is not null || hasFailed;

    public string? Problem { get; private set; }

    public bool IsBusy => voice is null ? fallback.IsBusy : sentences.IsBusy;

    public int SentencesToSay => voice is null ? fallback.SentencesToSay : sentences.SentencesToSay;

    public SpokenSentence? LatestSentence => voice is null ? fallback.LatestSentence : sentences.Latest;

    public DateTimeOffset? FirstSoundAt => voice is null ? fallback.FirstSoundAt : firstSoundAt;

    /// <summary>After a failure this tries again. The guide does that every minute, "Test voice" does it at once.</summary>
    public void Load()
    {
        lock (gate)
        {
            if (voice is not null)
            {
                return;
            }

            try
            {
                voice = new KokoroModel(EnsureModel(), new Microsoft.ML.OnnxRuntime.SessionOptions { IntraOpNumThreads = Threads });
                sounds = LoadSounds();
                Problem = null;
                log.Write("Tour guide's voice: Kokoro ready");
            }
            catch (Exception problem)
            {
                hasFailed = true;
                Problem = $"the voice could not start ({problem.Message}); what the tour guide says is only written in the log";
                log.Write($"Tour guide's voice: {Problem}");
                log.Failure("Starting the voice", problem);
            }
        }
    }

    /// <summary>When this fails, the guide still talks; Kokoro then skips the sounds it does not have.</summary>
    private KokoroSounds? LoadSounds()
    {
        try
        {
            return KokoroSounds.Load();
        }
        catch (Exception problem)
        {
            log.Write($"Tour guide's voice: local names will not be fitted to Kokoro's sounds ({problem.Message})");
            return null;
        }
    }

    public void Say(string sentence)
    {
        if (voice is null)
        {
            fallback.Say(sentence);
            return;
        }

        var written = sentence.Trim();
        sentences.Add(sounds?.Fit(written) ?? written, written);
    }

    /// <summary>The sentence, without the silence Kokoro puts around it but with a pause after it that is always the same.</summary>
    private float[] MakeSound(string sentence)
    {
        var chosen = settings.Current;
        var speaker = KokoroVoiceManager.GetVoice(chosen.Voice);
        var sound = voice!.Infer(Tokenizer.Tokenize(sentence, speaker.GetLangCode()), speaker, (float)chosen.VoiceSpeed);
        if (sound.Length == 0)
        {
            return [];
        }

        float[] withPause = [.. KokoroPlayback.PostProcessSamples(sound), .. new float[(int)(PauseAfterSentenceSeconds * SoundPlayer.SampleRate)]];
        return HeadsetFilter.Apply(withPause, chosen.HeadsetSound);
    }

    private void Play(float[] sound, CancellationToken stopped)
    {
        firstSoundAt ??= clock.Now;
        var headset = settings.Current.HeadsetSound;
        player.Play(sound, HeadsetFilter.Apply(new float[SoundPlayer.SampleRate], headset), HeadsetFilter.Ending(headset), stopped);
    }

    public void Stop()
    {
        fallback.Stop();
        sentences.Clear();
    }

    public void ForgetFirstSound()
    {
        fallback.ForgetFirstSound();
        firstSoundAt = null;
    }

    public void Dispose()
    {
        sentences.Clear();
        voice?.Dispose();
    }

    private string EnsureModel() => ModelFile.Ensure(
        Path.Combine(modelsFolder, "kokoro", ModelName), $"the tour guide's voice, {ModelName} (about 320 MB, once)", Model, new CheckedDownload(http), log);
}
