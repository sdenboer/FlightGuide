namespace FlightGuide.Core.Ports.Out;

/// <summary>The guide's voice: reads sentences aloud, one after the other, while the rest of the answer is still coming in.</summary>
public interface ITextToSpeech
{
    bool IsReady { get; }

    string? Problem { get; }

    /// <summary>Loads the voice; the first time it also downloads it. Does nothing when it is loaded already.</summary>
    void Load();

    void Say(string sentence);

    /// <summary>Stops talking straight away and forgets what was still to be said (you pressed the key).</summary>
    void Stop();

    /// <summary>Is it talking, or is there more to say?</summary>
    bool IsBusy { get; }

    /// <summary>With the one it is saying now.</summary>
    int SentencesToSay { get; }

    /// <summary>The sentence it is saying or said last. Null when it has said nothing yet, or was stopped.</summary>
    SpokenSentence? LatestSentence { get; }

    /// <summary>When the first sound of the latest answer started, or null (to show how long the guide took).</summary>
    DateTimeOffset? FirstSoundAt { get; }

    void ForgetFirstSound();
}
