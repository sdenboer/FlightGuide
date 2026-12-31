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
    [InlineData(HeadsetSound.Intercom)]
    [InlineData(HeadsetSound.Radio)]
    [InlineData(HeadsetSound.Handheld)]
    public void A_headset_lets_the_middle_through_and_not_the_lows_and_the_highs(HeadsetSound chosen)
    {
        var middle = Loudness(HeadsetFilter.Apply(Tone(1000), chosen));

        Assert.True(Loudness(HeadsetFilter.Apply(Tone(80), chosen)) < middle / 4);
        Assert.True(Loudness(HeadsetFilter.Apply(Tone(9000), chosen)) < middle / 4);
    }

    [Fact]
    public void A_handheld_adds_no_noise()
    {
        var silence = new float[SoundPlayer.SampleRate];

        Assert.Equal(silence, HeadsetFilter.Apply(silence, HeadsetSound.Handheld));
    }

    [Theory]
    [InlineData(HeadsetSound.Intercom)]
    [InlineData(HeadsetSound.Radio)]
    public void The_hiss_is_always_the_same_and_much_softer_than_the_voice(HeadsetSound chosen)
    {
        var hiss = HeadsetFilter.Apply(new float[SoundPlayer.SampleRate], chosen);

        Assert.InRange(Loudness(hiss), double.Epsilon, Loudness(HeadsetFilter.Apply(Tone(1000), chosen)) / 5);
        Assert.Equal(hiss, HeadsetFilter.Apply(new float[SoundPlayer.SampleRate], chosen));
    }

    [Fact]
    public void Only_a_radio_ends_with_static()
    {
        Assert.NotEmpty(HeadsetFilter.Ending(HeadsetSound.Radio));
        Assert.Empty(HeadsetFilter.Ending(HeadsetSound.Intercom));
        Assert.Empty(HeadsetFilter.Ending(HeadsetSound.Handheld));
        Assert.Empty(HeadsetFilter.Ending(HeadsetSound.Off));
    }

    private static float[] Tone(double hz) =>
        [.. Enumerable.Range(0, SoundPlayer.SampleRate).Select(i => (float)(0.1 * Math.Sin(2 * Math.PI * hz * i / SoundPlayer.SampleRate)))];

    private static double Loudness(float[] sound) => Math.Sqrt(sound.Average(sample => (double)sample * sample));
}
