using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>For a test in which no AI may be asked.</summary>
internal sealed class NeverAskedAi : IChatModel
{
    public static Dictionary<GuideAi, IChatModel> AsChatModels() => GuideAi.All.ToDictionary(ai => ai, _ => (IChatModel)new NeverAskedAi());

    public ChatReply Ask(string apiKey, ChatRequest request, Action<string> onText) => throw new InvalidOperationException("An AI was asked.");
}

/// <summary>For a test in which Whisper may not even be loaded.</summary>
internal sealed class NeverLoadedEars : ITranscriber
{
    public bool IsReady => false;

    public string? Where => null;

    public string? Problem => "Whisper has a problem.";

    public IReadOnlyList<string> GraphicsCards() => [];

    public void Load() => throw new InvalidOperationException("Whisper was loaded.");

    public string Transcribe(float[] audio, string hint) => throw new InvalidOperationException("Whisper was used.");
}
