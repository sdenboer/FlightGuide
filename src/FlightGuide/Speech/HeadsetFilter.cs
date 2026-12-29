using FlightGuide.Core.Domain.Settings;
using NAudio.Dsp;

namespace FlightGuide.Speech;

/// <summary>
/// Makes the guide's voice sound as if it comes through an aviation headset. It only changes the voice, and adds no noise,
/// so it also fits when you stand on the ground with the engine off.
/// </summary>
internal sealed class HeadsetFilter
{
    private const float FilterQ = 0.707f;                                      // the flattest filter, without a peak at its edge
    private const float PresenceQ = 1;

    private static readonly HeadsetFilter Light = new()
    {
        LowestHz = 300, HighestHz = 3400, ThresholdDb = -22, Ratio = 3, AttackSeconds = 0.005, ReleaseSeconds = 0.08,
        DriveDb = 0, PresenceHz = 1900, PresenceDb = 0, LevelDb = 6,
    };

    private static readonly HeadsetFilter Medium = new()
    {
        LowestHz = 350, HighestHz = 3300, ThresholdDb = -28, Ratio = 5, AttackSeconds = 0.003, ReleaseSeconds = 0.06,
        DriveDb = 18, PresenceHz = 1900, PresenceDb = 5, LevelDb = -8,
    };

    private static readonly HeadsetFilter Strong = new()
    {
        LowestHz = 450, HighestHz = 2800, ThresholdDb = -32, Ratio = 8, AttackSeconds = 0.002, ReleaseSeconds = 0.05,
        DriveDb = 28.5, PresenceHz = 1700, PresenceDb = 7, LevelDb = -14,
    };

    /// <summary>A headset lets through what is between these two.</summary>
    private float LowestHz { get; init; }

    private float HighestHz { get; init; }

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

    /// <summary>The same voice, as long as it was, through the headset you chose.</summary>
    public static float[] Apply(float[] sound, HeadsetSound chosen) => chosen switch
    {
        HeadsetSound.Light => Light.Through(sound),
        HeadsetSound.Medium => Medium.Through(sound),
        HeadsetSound.Strong => Strong.Through(sound),
        _ => sound,
    };

    private float[] Through(float[] sound)
    {
        var withoutLows = Filtered(sound, LowCut(), LowCut());
        var crunchy = Driven(Compressed(withoutLows));
        var presence = BiQuadFilter.PeakingEQ(SoundPlayer.SampleRate, PresenceHz, PresenceQ, PresenceDb);
        BiQuadFilter[] speaker = DriveDb > 0
            ? [presence, HighCut(), HighCut(), LowCut()]                       // the crunch made new lows
            : [presence, HighCut(), HighCut()];
        var heard = Filtered(crunchy, speaker);
        var level = Factor(LevelDb);
        return [.. heard.Select(sample => (float)(sample * level))];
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
