using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>
/// Reads a section of a Wikipedia article aloud with the guide's voice. Whatever the pilot presses after that cuts it off, like it cuts
/// off the guide.
/// </summary>
public sealed class ArticleReader(ChatTurn conversation, ITourGuide guide, ITextToSpeech voice, IPronouncer? pronouncer = null)
{
    private readonly Lock gate = new();
    private SectionBeingRead? latest;
    private int? startedAt;                                      // the number of the interruption that the latest one started with

    /// <summary>What is being read; null when it has ended or was cut off.</summary>
    public SectionBeingRead? Reading
    {
        get
        {
            lock (gate)
            {
                return startedAt == conversation.Interruptions && voice.IsBusy ? latest : null;
            }
        }
    }

    /// <summary>False when the pilot is talking.</summary>
    public bool Read(SectionBeingRead section, string title, string text, Func<bool> isPilotTalking)
    {
        var sentences = WithLocalNames(SpokenArticle.SentencesOf(title, text));
        lock (gate)
        {
            startedAt = conversation.SayInstead(sentences, isPilotTalking);
            latest = section;
            return startedAt is not null;
        }
    }

    public void Stop()
    {
        if (Reading is not null)
        {
            conversation.Interrupt();
        }
    }

    private List<string> WithLocalNames(IEnumerable<string> sentences)
    {
        if (pronouncer is null)
        {
            return [.. sentences];
        }

        var localNames = new LocalNamePronunciation(guide.LocalNames());
        return [.. sentences.Select(sentence => localNames.AddMissing(sentence, pronouncer).Sentence)];
    }
}
