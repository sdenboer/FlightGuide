using System.Diagnostics;
using System.Globalization;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;
using Whisper.net.Ggml;
using Whisper.net.LibraryLoader;
using Whisper.net;

namespace FlightGuide.Speech;

/// <summary>
/// The guide's ears: Whisper (whisper.cpp through Whisper.net), on the CPU or on the graphics card you chose. The model is downloaded the first time
/// into the models folder. A voice detector first cuts out the silence, so Whisper cannot "hear" the hint names in noise.
/// </summary>
internal sealed class WhisperNetTranscriber(ISettingsStore settings, ActivityLog log, string modelsFolder) : ITranscriber, IDisposable
{
    private const int Threads = 4;
    private const string Language = "en";

    private static readonly Dictionary<string, GgmlType> Models = new()
    {
        ["base.en"] = GgmlType.BaseEn,
        ["small.en"] = GgmlType.SmallEn,
        ["large-v3-turbo"] = GgmlType.LargeV3Turbo,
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
            var modelPath = EnsureFile($"ggml-{model}.bin", () => WhisperGgmlDownloader.Default.GetGgmlModelAsync(GgmlTypeOf(model)));
            var vadPath = EnsureFile("silero-vad.bin", () => WhisperGgmlDownloader.Default.GetGgmlSileroVadModelAsync(SileroVadType.V6_2_0));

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

    private static GgmlType GgmlTypeOf(string model) =>
        Models.TryGetValue(model, out var type) ? type : throw new InvalidOperationException($"Unknown speech model {model}");

    private string EnsureFile(string name, Func<Task<Stream>> download) =>
        ModelFile.Ensure(Path.Combine(modelsFolder, "whisper", name), $"{name} (once)", download, log);
}
