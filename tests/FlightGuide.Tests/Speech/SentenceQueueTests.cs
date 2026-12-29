using System.Collections.Concurrent;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Speech;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Speech;

public class SentenceQueueTests
{
    private const string Unsayable = "Unsayable.";
    private const string Unplayable = "Unplayable.";
    private const string Slow = "Slow.";

    private static readonly TimeSpan LongEnough = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan AMoment = TimeSpan.FromMilliseconds(100);

    private readonly BlockingCollection<string> made = [];
    private readonly BlockingCollection<string> started = [];
    private readonly SemaphoreSlim sentenceEnds = new(0);
    private readonly ManualResetEventSlim slowSoundIsMade = new();
    private readonly ListLogWriter logLines = new();
    private readonly FakeClock clock = new();
    private readonly SentenceQueue queue;

    public SentenceQueueTests() => queue = new SentenceQueue(MakeSound, Play, new ActivityLog(clock, logLines), clock);

    /// <summary>A "sound" that is just the letters, so the test can see which sentence is played.</summary>
    private float[] MakeSound(string sentence)
    {
        made.Add(sentence);
        if (sentence == Unsayable)
        {
            throw new InvalidOperationException("no sound for this");
        }

        if (sentence == Slow)
        {
            slowSoundIsMade.Wait(LongEnough);
        }

        return [.. sentence.Select(letter => (float)letter)];
    }

    private void Play(float[] sound, CancellationToken stopped)
    {
        var sentence = string.Concat(sound.Select(letter => (char)letter));
        if (sentence == Unplayable)
        {
            throw new InvalidOperationException("no speakers");
        }

        started.Add(sentence);
        WaitHandle.WaitAny([sentenceEnds.AvailableWaitHandle, stopped.WaitHandle]);
        sentenceEnds.Wait(0);
    }

    private void Add(string sentence) => queue.Add(sentence, sentence);

    private string? NextStarted(TimeSpan wait) => started.TryTake(out var sentence, wait) ? sentence : null;

    [Fact]
    public void The_next_sentence_waits_until_the_one_before_it_has_ended()
    {
        Add("One.");
        Add("Two.");

        Assert.Equal("One.", NextStarted(LongEnough));
        Assert.Null(NextStarted(AMoment));

        sentenceEnds.Release();
        Assert.Equal("Two.", NextStarted(LongEnough));
        Assert.True(queue.IsBusy);
    }

    [Fact]
    public void The_sound_of_the_next_sentence_is_made_while_the_one_before_it_is_said()
    {
        Add("One.");
        Add("Two.");

        Assert.Equal("One.", NextStarted(LongEnough));
        Assert.True(made.TryTake(out _, LongEnough));
        Assert.True(made.TryTake(out var next, LongEnough));
        Assert.Equal("Two.", next);
        Assert.Empty(started);
    }

    [Fact]
    public void After_a_stop_the_waiting_sentences_are_forgotten_and_a_new_one_starts_at_once()
    {
        Add("One.");
        Add("Two.");
        Assert.Equal("One.", NextStarted(LongEnough));

        queue.Clear();
        Assert.True(SpinWait.SpinUntil(() => !queue.IsBusy, LongEnough));

        Add("Three.");
        Assert.Equal("Three.", NextStarted(LongEnough));
    }

    [Theory]
    [InlineData(Unsayable, "no sound for this")]
    [InlineData(Unplayable, "no speakers")]
    public void A_sentence_that_goes_wrong_is_in_the_log_and_the_next_one_is_still_said(string sentence, string problem)
    {
        Add(sentence);
        Add("Two.");

        Assert.Equal("Two.", NextStarted(LongEnough));
        sentenceEnds.Release();
        Assert.True(SpinWait.SpinUntil(() => !queue.IsBusy, LongEnough));
        Assert.Contains(problem, Assert.Single(logLines.Lines));
    }

    [Fact]
    public void A_sentence_that_is_stopped_while_its_sound_is_made_is_never_heard()
    {
        Add(Slow);
        Assert.True(made.TryTake(out _, LongEnough));

        queue.Clear();
        Add("Two.");
        slowSoundIsMade.Set();

        Assert.Equal("Two.", NextStarted(LongEnough));
    }

    [Fact]
    public void The_latest_sentence_is_the_one_that_is_heard_as_it_was_written()
    {
        queue.Add("In fourteen-eighty-two.", "In 1482.");
        Add("Two.");
        Assert.Equal("In fourteen-eighty-two.", NextStarted(LongEnough));
        Assert.True(made.TryTake(out _, LongEnough) && made.TryTake(out _, LongEnough));
        Assert.Equal(new SpokenSentence("In 1482.", EndedAt: null), queue.Latest);

        sentenceEnds.Release();
        Assert.Equal("Two.", NextStarted(LongEnough));
        Assert.Equal(new SpokenSentence("Two.", EndedAt: null), queue.Latest);
    }

    [Fact]
    public void After_the_last_sentence_it_is_known_when_it_ended()
    {
        Add("One.");
        Assert.Equal("One.", NextStarted(LongEnough));

        sentenceEnds.Release();
        Assert.True(SpinWait.SpinUntil(() => !queue.IsBusy, LongEnough));

        Assert.Equal(new SpokenSentence("One.", clock.Now), queue.Latest);
    }

    [Fact]
    public void A_sentence_that_cannot_be_said_does_not_end_the_one_that_is_heard()
    {
        Add("One.");
        Assert.Equal("One.", NextStarted(LongEnough));

        Add(Unsayable);
        Assert.True(SpinWait.SpinUntil(() => queue.SentencesToSay == 1, LongEnough));

        Assert.Equal(new SpokenSentence("One.", EndedAt: null), queue.Latest);
    }

    [Fact]
    public void After_a_stop_there_is_no_latest_sentence_at_once_and_it_stays_that_way()
    {
        Add("One.");
        Assert.Equal("One.", NextStarted(LongEnough));

        queue.Clear();
        Assert.Null(queue.Latest);

        Add("Two.");                                             // starts when the player is done with the first one
        Assert.Equal("Two.", NextStarted(LongEnough));
        Assert.Equal(new SpokenSentence("Two.", EndedAt: null), queue.Latest);
    }
}
