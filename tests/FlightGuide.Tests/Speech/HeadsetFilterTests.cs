using FlightGuide.Core.Domain.Settings;
using FlightGuide.Speech;

namespace FlightGuide.Tests.Speech;

public class HeadsetFilterTests
{
    [Fact]
    public void Off_changes_nothing_and_is_what_you_start_with()
    {
        var tone = Tone(1000);

        Assert.Equal(HeadsetSound.Off, new GuideSettings().HeadsetSound);
        Assert.Same(tone, HeadsetFilter.Apply(tone, HeadsetSound.Off));
    }

    [Theory]
    [InlineData(HeadsetSound.Light)]
    [InlineData(HeadsetSound.Medium)]
    [InlineData(HeadsetSound.Strong)]
    public void A_headset_lets_the_middle_through_and_not_the_lows_and_the_highs(HeadsetSound chosen)
    {
        var middle = Loudness(HeadsetFilter.Apply(Tone(1000), chosen));

        Assert.True(Loudness(HeadsetFilter.Apply(Tone(80), chosen)) < middle / 4);
        Assert.True(Loudness(HeadsetFilter.Apply(Tone(9000), chosen)) < middle / 4);
    }

    [Theory]
    [InlineData(HeadsetSound.Light)]
    [InlineData(HeadsetSound.Medium)]
    [InlineData(HeadsetSound.Strong)]
    public void It_adds_no_noise(HeadsetSound chosen)
    {
        var silence = new float[SoundPlayer.SampleRate];

        Assert.Equal(silence, HeadsetFilter.Apply(silence, chosen));
    }

    private static float[] Tone(double hz) =>
        [.. Enumerable.Range(0, SoundPlayer.SampleRate).Select(i => (float)(0.1 * Math.Sin(2 * Math.PI * hz * i / SoundPlayer.SampleRate)))];

    private static double Loudness(float[] sound) => Math.Sqrt(sound.Average(sample => (double)sample * sample));
}
