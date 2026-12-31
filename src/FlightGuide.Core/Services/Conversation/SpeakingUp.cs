using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>The guide talking by itself: when it is quiet, it tells about a place that FlightGuide picks. Also remembers what it is telling, for the page.</summary>
internal sealed class SpeakingUp(
    ITourGuide guide, ChatTurn conversation, ArticleReader articleReader, ITextToSpeech voice, ISettingsStore settings, VoiceChatStatus session, IClock clock)
{
    /// <summary>How long the page still shows what the guide told about.</summary>
    private static readonly TimeSpan ShowAfterTelling = TimeSpan.FromSeconds(30);

    private bool isTalking;                                      // the voice may still be saying the last answer or story
    private volatile bool isQuiet;                               // not talking by itself; not saved, so a new start always talks
    private volatile StoryBeingTold? saying;                     // that story, or null for an answer; the page shows it a little longer
    private (RegionChapter Chapter, int Interruptions)? notHeardYet;      // the story from the area it is telling, and the interruptions before it

    public bool IsQuiet
    {
        get => isQuiet;
        set => isQuiet = value;
    }

    /// <summary>The story on the page, from the first word on, which is before the AI has finished it. Null when there is none.</summary>
    public PlaceBeingTold? Telling()
    {
        if (saying is not { } told || (!voice.IsBusy && IsLongOver(told)))
        {
            return null;
        }

        return told.Story.Places[0].Marker is { } place && guide.WhereNow(told.Story) is { } now ? new PlaceBeingTold(told.Story.Kind, place, now) : null;
    }

    public void StopShowing() => saying = null;

    private bool IsLongOver(StoryBeingTold told) => clock.Now - told.HeardAt > ShowAfterTelling;

    /// <summary>Tells about the place FlightGuide picks, if there is one and nobody is talking.</summary>
    public void Step(bool isPilotTalking)
    {
        RememberWhatYouHeard();
        if (articleReader.Reading is not null)
        {
            WhileReading();
            return;
        }

        if (voice.IsBusy)
        {
            if (isTalking)
            {
                Talking(saying?.Story);                               // the pause starts when the guide has finished
            }

            return;
        }

        isTalking = false;
        if (saying is { } last && IsLongOver(last))
        {
            saying = null;
        }

        if (isPilotTalking || isQuiet || !settings.Current.SpeaksWithoutAQuestion() || guide.NextStory() is not { } story)
        {
            return;
        }

        if (!conversation.IsReadyFor(story))
        {
            return;                                              // looks again in a second; the pilot can ask something in the meantime
        }

        Tell(story);
    }

    /// <summary>False when the guide said nothing.</summary>
    public bool Tell(Story story)
    {
        saying = new StoryBeingTold(story, DateTimeOffset.MinValue);
        var interruptionsBefore = conversation.Interruptions;
        var answer = conversation.PointOut(story);
        if (answer.Length > 0)
        {
            session.Problem = null;
            session.AddLine(Speaker.Guide, NameMarkup.Plain(answer), clock.Now.ToString("HH:mm"), conversation.IsFromWikipedia);
            Talking(story);
            notHeardYet = story.Chapter is { } chapter ? (chapter, interruptionsBefore) : null;
        }
        else if (conversation.WasInterrupted || conversation.WasTooLate)
        {
            return false;                                        // the pilot came first, or you flew past: the place is not told yet
        }

        guide.MarkTold(story);
        return answer.Length > 0;
    }

    /// <summary>A story counts as heard from its last sentence on, and not when you cut it off before that or the voice does not work.</summary>
    private void RememberWhatYouHeard()
    {
        if (notHeardYet is not var (chapter, interruptionsBefore) || voice.SentencesToSay > 1)
        {
            return;
        }

        notHeardYet = null;
        if (conversation.Interruptions == interruptionsBefore && voice.Problem is null)
        {
            guide.MarkHeard(chapter);
        }
    }

    /// <summary>Without a flight the panel has no stop button, and a long section takes ten minutes.</summary>
    private void WhileReading()
    {
        if (guide.CurrentGuideBook().IsOk())
        {
            Talking(null);                                       // the pause starts when the section has been read
        }
        else
        {
            articleReader.Stop();
        }
    }

    /// <summary>The guide is talking: this story, or an answer when it is null.</summary>
    public void Talking(Story? story)
    {
        (isTalking, saying) = (true, story is null ? null : new StoryBeingTold(story, clock.Now));
        guide.GuideIsTalking(story);
    }

    /// <param name="HeardAt">When the guide was last heard telling it.</param>
    private sealed record StoryBeingTold(Story Story, DateTimeOffset HeardAt);
}
