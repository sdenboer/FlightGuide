using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Speech;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Speech;

/// <summary>Whisper really listening: Windows says a sentence, Whisper writes it down. Downloads the base.en model the first time.</summary>
public class WhisperNetTranscriberTests
{
    private const int BytesPerSample = 2;
    private const int WaveHeaderBytes = 44;
    private static readonly HttpClient Web = new();

    [IntegrationFact]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public void It_writes_down_what_was_said_and_nothing_for_silence()
    {
        var settings = new FakeSettings { Current = new GuideSettings { WhisperModel = "base.en" } };
        var log = new ActivityLog(new FakeClock(), new ListLogWriter());
        using var ears = new WhisperNetTranscriber(settings, log, ModelsFolder(), Web);

        var said = ears.Transcribe(Speak("What is that tall tower out of my left window?"), "Dom Tower");
        var silence = ears.Transcribe(new float[ITranscriber.SampleRate * 2], "Dom Tower");

        Assert.Contains("tower", said, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("", silence);
        Assert.True(ears.IsReady);
        Assert.Equal("CPU", ears.Where);
    }

    [IntegrationFact]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public void It_listens_on_every_graphics_card_and_switches_without_a_restart()
    {
        var settings = new FakeSettings { Current = new GuideSettings { WhisperModel = "base.en" } };
        using var ears = new WhisperNetTranscriber(settings, new ActivityLog(new FakeClock(), new ListLogWriter()), ModelsFolder(), Web);
        var question = Speak("What is that tall tower out of my left window?");
        ears.Load();                                             // first on the CPU

        foreach (var card in ears.GraphicsCards())
        {
            settings.Current = settings.Current with { WhisperDevice = card };
            var said = ears.Transcribe(question, "Dom Tower");

            Assert.Contains("tower", said, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(card, ears.Where);
            Assert.Null(ears.Problem);
            Console.WriteLine($"Whisper ran on: {ears.Where}");
        }
    }

    [IntegrationFact]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public void Without_the_chosen_graphics_card_it_says_so_and_listens_on_the_cpu()
    {
        var settings = new FakeSettings { Current = new GuideSettings { WhisperModel = "base.en", WhisperDevice = "A card of another PC" } };
        using var ears = new WhisperNetTranscriber(settings, new ActivityLog(new FakeClock(), new ListLogWriter()), ModelsFolder(), Web);

        var said = ears.Transcribe(Speak("What is that tall tower out of my left window?"), "Dom Tower");

        Assert.Contains("tower", said, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("CPU", ears.Where);
        Assert.Contains("A card of another PC", ears.Problem);
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static float[] Speak(string sentence)
    {
        var file = Path.Combine(Path.GetTempPath(), $"flightguide-test-{Guid.NewGuid():N}.wav");
        try
        {
            using (var voice = new SpeechSynthesizer())
            {
                voice.SetOutputToWaveFile(file, new SpeechAudioFormatInfo(ITranscriber.SampleRate, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
                voice.Speak(sentence);
            }

            var bytes = File.ReadAllBytes(file);
            var speech = Enumerable.Range(0, (bytes.Length - WaveHeaderBytes) / BytesPerSample)
                .Select(index => BitConverter.ToInt16(bytes, WaveHeaderBytes + index * BytesPerSample) / (float)short.MaxValue);
            var pause = new float[ITranscriber.SampleRate];
            return [.. pause, .. speech, .. pause];
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>data\models, the same place the app keeps them.</summary>
    private static string ModelsFolder() => TestFiles.Repository("data", "models");

    [IntegrationFact]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public void After_a_model_that_cannot_be_loaded_the_one_before_it_works_again()
    {
        var folder = Directory.CreateTempSubdirectory("flightguide-ears");
        var models = folder.CreateSubdirectory("whisper").FullName;
        File.Copy(Path.Combine(ModelsFolder(), "whisper", "ggml-base.en.bin"), Path.Combine(models, "ggml-base.en.bin"));
        File.Copy(Path.Combine(ModelsFolder(), "whisper", "silero-vad.bin"), Path.Combine(models, "silero-vad.bin"));
        File.WriteAllText(Path.Combine(models, "ggml-small.en.bin"), "damaged");
        var settings = new FakeSettings { Current = new GuideSettings { WhisperModel = "base.en" } };
        using var offline = new HttpClient(new FakeHttpHandler((_, _) => throw new HttpRequestException("no such host")));
        try
        {
            using var ears = new WhisperNetTranscriber(settings, new ActivityLog(new FakeClock(), new ListLogWriter()), folder.FullName, offline);
            var question = Speak("What is that tall tower out of my left window?");
            ears.Load();
            settings.Current = settings.Current with { WhisperModel = "small.en" };
            Assert.ThrowsAny<Exception>(() => ears.Transcribe(question, ""));

            settings.Current = settings.Current with { WhisperModel = "base.en" };

            Assert.Contains("tower", ears.Transcribe(question, ""), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
