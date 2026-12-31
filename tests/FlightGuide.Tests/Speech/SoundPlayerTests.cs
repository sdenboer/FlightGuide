using System.Diagnostics;
using FlightGuide.Speech;

namespace FlightGuide.Tests.Speech;

/// <summary>Plays silence on the real speakers, so you hear nothing.</summary>
public class SoundPlayerTests
{
    private const int Seconds = 2;

    private static readonly float[] Silence = new float[Seconds * SoundPlayer.SampleRate];

    private int sentencesToSay = 1;

    [IntegrationFact]
    public void It_returns_when_the_sound_has_ended()
    {
        var watch = Stopwatch.StartNew();

        Player().Play(Silence, Silence, [], CancellationToken.None);

        Assert.InRange(watch.Elapsed.TotalSeconds, Seconds - 0.1, Seconds + 1);
        Console.WriteLine($"{Seconds} s of sound took {watch.Elapsed.TotalSeconds:F2} s");
    }

    [IntegrationFact]
    public void Two_sentences_and_the_ending_are_played_after_each_other()
    {
        var player = Player();
        var watch = Stopwatch.StartNew();

        sentencesToSay = 2;
        player.Play(Silence, Silence, Silence, CancellationToken.None);
        sentencesToSay = 1;
        player.Play(Silence, Silence, Silence, CancellationToken.None);

        Assert.InRange(watch.Elapsed.TotalSeconds, 3 * Seconds - 0.1, 3 * Seconds + 1);
    }

    [IntegrationFact]
    public void It_returns_at_once_when_it_is_stopped()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        var watch = Stopwatch.StartNew();

        Player().Play(Silence, Silence, [], stop.Token);

        Assert.True(watch.Elapsed.TotalSeconds < 1, $"took {watch.Elapsed.TotalSeconds:F2} s");
        Console.WriteLine($"stopped after {watch.Elapsed.TotalSeconds:F2} s");
    }

    private SoundPlayer Player() => new(() => sentencesToSay);
}
