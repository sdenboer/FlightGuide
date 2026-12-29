using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Speech;

/// <summary>The guide's voice for testing: says nothing aloud, but writes each sentence in the log, so you can read what the guide would say.</summary>
internal sealed class MockTextToSpeech(ActivityLog log, IClock clock) : ITextToSpeech
{
    public bool IsReady => true;

    public string? Problem => null;

    public bool IsBusy => false;

    public int SentencesToSay => 0;

    /// <summary>Nothing is heard, so there is no moment at which a sentence starts or ends.</summary>
    public SpokenSentence? LatestSentence => null;

    public DateTimeOffset? FirstSoundAt { get; private set; }

    public void Load()
    {
    }

    public void Say(string sentence)
    {
        FirstSoundAt ??= clock.Now;
        log.WriteConversation($"Tour guide says: {NameMarkup.Plain(sentence.Trim())}");
    }

    public void Stop()
    {
    }

    public void ForgetFirstSound() => FirstSoundAt = null;
}
