namespace FlightGuide.Core.Ports.Out;

/// <summary>The guide's ears: turns what you said into text, on this PC (your voice never leaves it).</summary>
public interface ITranscriber
{
    /// <summary>Whisper listens at 16 kHz.</summary>
    public const int SampleRate = 16_000;

    bool IsReady { get; }

    /// <summary>"CPU" or the name of the graphics card, once loaded.</summary>
    string? Where { get; }

    /// <summary>Why it is not working the way you chose (the graphics card is not there, say), or null.</summary>
    string? Problem { get; }

    /// <summary>Names of the graphics cards of this PC that can do the listening.</summary>
    IReadOnlyList<string> GraphicsCards();

    /// <summary>Loads the model; the first time it also downloads it. Does nothing when it is loaded already.</summary>
    void Load();

    /// <summary>What was said, in English. The hint is place names from the guide book, so they are spelled right. Silence and noise give an empty text.</summary>
    string Transcribe(float[] audio, string hint);
}
