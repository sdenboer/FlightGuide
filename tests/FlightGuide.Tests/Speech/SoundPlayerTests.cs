using System.Diagnostics;
using FlightGuide.Speech;

namespace FlightGuide.Tests.Speech;

/// <summary>Plays silence on the real speakers, so you hear nothing.</summary>
public class SoundPlayerTests
{
    private const int Seconds = 2;

    private static readonly float[] Silence = new float[Seconds * SoundPlayer.SampleRate];

    [IntegrationFact]
    public void It_returns_when_the_sound_has_ended()
    {
        var watch = Stopwatch.StartNew();

        SoundPlayer.Play(Silence, CancellationToken.None);

        Assert.InRange(watch.Elapsed.TotalSeconds, Seconds - 0.1, Seconds + 1);
        Console.WriteLine($"{Seconds} s of sound took {watch.Elapsed.TotalSeconds:F2} s");
    }

    [IntegrationFact]
    public void It_returns_at_once_when_it_is_stopped()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        var watch = Stopwatch.StartNew();

        SoundPlayer.Play(Silence, stop.Token);

        Assert.True(watch.Elapsed.TotalSeconds < 1, $"took {watch.Elapsed.TotalSeconds:F2} s");
        Console.WriteLine($"stopped after {watch.Elapsed.TotalSeconds:F2} s");
    }
}
