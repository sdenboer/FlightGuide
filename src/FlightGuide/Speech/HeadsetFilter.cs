using FlightGuide.Core.Domain.Settings;
using NAudio.Dsp;

namespace FlightGuide.Speech;

/// <summary>
/// Makes the guide's voice sound as if it comes through the intercom, the aircraft's radio or a handheld radio. The intercom and
/// the radio hiss softly while the guide talks. The engine is not in it: the simulator already makes that sound.
/// </summary>
internal sealed class HeadsetFilter
{
    private const float FilterQ = 0.707f;                                      // the flattest filter, without a peak at its edge
    private const float PresenceQ = 1;
    private const float EffortHz = 1800;
    private const float EffortSlope = 0.8f;
    private const double StaticFadeSeconds = 0.02;                             // the hiss drops for a moment, so that you hear the static
    private const int NoiseSeed = 1;                                           // the same sentence always sounds the same

    private static readonly HeadsetFilter Intercom = new()
    {
        LowestHz = 250, HighestHz = 5500, EffortDb = 4, HissDb = -56, ThresholdDb = -30, Ratio = 3, AttackSeconds = 0.004, ReleaseSeconds = 0.12,
        DriveDb = 6, PresenceHz = 2600, PresenceDb = 2.4f, LevelDb = 4.2,
    };

    private static readonly HeadsetFilter Radio = new()
    {
        LowestHz = 270, HighestHz = 2500, EffortDb = 4, HissDb = -48, ThresholdDb = -32, Ratio = 5, AttackSeconds = 0.004, ReleaseSeconds = 0.12,
        DriveDb = 12, PresenceHz = 2600, PresenceDb = 2.4f, LevelDb = 1.8, StaticDb = -35, StaticSeconds = 0.07,
    };

    private static readonly HeadsetFilter Handheld = new()
    {
        LowestHz = 350, HighestHz = 3300, ThresholdDb = -28, Ratio = 5, AttackSeconds = 0.003, ReleaseSeconds = 0.06,
        DriveDb = 18, PresenceHz = 1900, PresenceDb = 5, LevelDb = -8,
    };

    /// <summary>A headset lets through what is between these two.</summary>
    private float LowestHz { get; init; }

    private float HighestHz { get; init; }

    /// <summary>Someone who talks over an engine puts more effort in their voice, which makes it brighter.</summary>
    private float EffortDb { get; init; }

    /// <summary>The noise of the microphone and the amplifier. Null when there is none.</summary>
    private double? HissDb { get; init; }

    /// <summary>What is louder than this is made softer, so that loud and soft words come closer together.</summary>
    private double ThresholdDb { get; init; }

    private double Ratio { get; init; }

    private double AttackSeconds { get; init; }

    private double ReleaseSeconds { get; init; }

    /// <summary>How hard the voice is pushed into the microphone: more gives more crunch.</summary>
    private double DriveDb { get; init; }

    /// <summary>The nasal sound of a small speaker.</summary>
    private float PresenceHz { get; init; }

    private float PresenceDb { get; init; }

    /// <summary>Makes the voice as loud as it is without a headset.</summary>
    private double LevelDb { get; init; }

    private double StaticDb { get; init; }

    /// <summary>How long a receiver takes to notice that the other side has stopped. Until then you hear static.</summary>
    private double StaticSeconds { get; init; }

    /// <summary>The same voice, as long as it was, through the headset you chose.</summary>
    public static float[] Apply(float[] sound, HeadsetSound chosen) => Chosen(chosen)?.Through(sound) ?? sound;

    /// <summary>What you still hear after the last sentence. Empty when that is nothing.</summary>
    public static float[] Ending(HeadsetSound chosen) => Chosen(chosen)?.Static() ?? [];

    private static HeadsetFilter? Chosen(HeadsetSound chosen) => chosen switch
    {
        HeadsetSound.Intercom => Intercom,
        HeadsetSound.Radio => Radio,
        HeadsetSound.Handheld => Handheld,
        _ => null,
    };

    private float[] Through(float[] sound)
    {
        var spokenUp = Filtered(sound, BiQuadFilter.HighShelf(SoundPlayer.SampleRate, EffortHz, EffortSlope, EffortDb));
        // before the compressor, so that the hiss is softer under the voice than in a pause, as in a real one
        var atMicrophone = HissDb is { } hiss ? Hissing(spokenUp, Factor(hiss)) : spokenUp;
        var withoutLows = Filtered(atMicrophone, LowCut(), LowCut());
        var crunchy = Driven(Compressed(withoutLows));
        var presence = BiQuadFilter.PeakingEQ(SoundPlayer.SampleRate, PresenceHz, PresenceQ, PresenceDb);
        var heard = Filtered(crunchy, presence, HighCut(), HighCut(), LowCut());       // the crunch made new lows
        var level = Factor(LevelDb);
        return [.. heard.Select(sample => (float)(sample * level))];
    }

    private float[] Static()
    {
        var noise = Hissing(new float[(int)(StaticSeconds * SoundPlayer.SampleRate)], Factor(StaticDb));
        return Faded(Filtered(noise, LowCut(), HighCut()));
    }

    private static float[] Hissing(float[] sound, double loudness)
    {
        var random = new Random(NoiseSeed);
        var highest = loudness * Math.Sqrt(3);                                 // evenly spread noise is this much higher than it is loud
        return [.. sound.Select(sample => (float)(sample + (random.NextDouble() * 2 - 1) * highest))];
    }

    private static float[] Faded(float[] sound)
    {
        var fade = StaticFadeSeconds * SoundPlayer.SampleRate;
        return [.. sound.Select((sample, i) => (float)(sample * Math.Min(1, Math.Min(i, sound.Length - 1 - i) / fade)))];
    }

    private BiQuadFilter LowCut() => BiQuadFilter.HighPassFilter(SoundPlayer.SampleRate, LowestHz, FilterQ);

    private BiQuadFilter HighCut() => BiQuadFilter.LowPassFilter(SoundPlayer.SampleRate, HighestHz, FilterQ);

    private static float[] Filtered(float[] sound, params BiQuadFilter[] filters) =>
        [.. sound.Select(sample => filters.Aggregate(sample, (filtered, filter) => filter.Transform(filtered)))];

    /// <summary>Follows how loud the voice is, quickly when it gets louder and slowly when it gets softer.</summary>
    private float[] Compressed(float[] sound)
    {
        var threshold = Factor(ThresholdDb);
        var attack = Step(AttackSeconds);
        var release = Step(ReleaseSeconds);
        var compressed = new float[sound.Length];
        var power = 0.0;
        for (var i = 0; i < sound.Length; i++)
        {
            var now = (double)sound[i] * sound[i];
            power += (now - power) * (now > power ? attack : release);
            var loudness = Math.Sqrt(power);
            var gain = loudness > threshold ? Math.Pow(loudness / threshold, 1 / Ratio - 1) : 1;
            compressed[i] = (float)(sound[i] * gain);
        }

        return compressed;
    }

    /// <summary>Too loud for the microphone, so the tops of the waves are rounded off.</summary>
    private float[] Driven(float[] sound)
    {
        var drive = Factor(DriveDb);
        return [.. sound.Select(sample => (float)Math.Tanh(sample * drive))];
    }

    /// <summary>How far to move to the new loudness with every sample.</summary>
    private static double Step(double seconds) => 1 - Math.Exp(-1 / (seconds * SoundPlayer.SampleRate));

    private static double Factor(double decibels) => Math.Pow(10, decibels / 20);
}
