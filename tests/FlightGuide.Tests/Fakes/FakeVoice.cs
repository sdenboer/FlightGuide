using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>A voice that only remembers what it was asked to say.</summary>
internal sealed class FakeVoice : ITextToSpeech
{
    public List<string> Said { get; } = [];

    public int Stops { get; private set; }

    public bool IsReady { get; set; } = true;

    public string? Problem { get; set; }

    public bool IsBusy { get; set; }

    public int SentencesToSay { get; set; }

    public SpokenSentence? LatestSentence { get; set; }

    public DateTimeOffset? FirstSoundAt { get; set; }

    public Exception? Failure { get; set; }

    public int Loads { get; private set; }

    public void Load()
    {
        Loads++;
        IsReady = true;
    }

    public void Say(string sentence)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Said.Add(sentence.Trim());
    }

    public void Stop() => Stops++;

    public void ForgetFirstSound() => FirstSoundAt = null;
}

internal sealed class FakeEars : ITranscriber
{
    public bool IsReady { get; set; } = true;

    public string? Where => "CPU";

    public string? Problem => null;

    public IReadOnlyList<string> GraphicsCards() => [];

    public string Heard { get; set; } = "What's that?";

    /// <summary>What happens while Whisper is still working.</summary>
    public Action? WhileTranscribing { get; set; }

    public string? Hint { get; private set; }

    public Exception? LoadFailure { get; set; }

    public void Load() => IsReady = LoadFailure is null ? true : throw LoadFailure;

    public string Transcribe(float[] audio, string hint)
    {
        Hint = hint;
        WhileTranscribing?.Invoke();
        return Heard;
    }
}

internal sealed class FakeRecorder : IRecorder
{
    public string? Microphone { get; private set; }

    public Exception? Failure { get; set; }

    public void Start(string microphoneName) => Microphone = Failure is null ? microphoneName : throw Failure;

    public double Seconds { get; set; } = 1;

    public float[] Stop() => new float[(int)(Seconds * ITranscriber.SampleRate)];
}
