using NAudio.Wave;

namespace FlightGuide.Speech;

/// <summary>Plays Kokoro's sound on the Windows default speakers.</summary>
internal static class SoundPlayer
{
    public const int SampleRate = 24_000;

    private static readonly TimeSpan LongestSound = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan TimeToStop = TimeSpan.FromSeconds(1);

    /// <summary>Returns when the sound has ended, or at once when it is stopped.</summary>
    public static void Play(float[] sound, CancellationToken stopped)
    {
        if (sound.Length == 0)
        {
            return;
        }

        var bytes = new byte[sound.Length * sizeof(float)];
        Buffer.BlockCopy(sound, 0, bytes, 0, bytes.Length);
        using var stream = new RawSourceWaveStream(bytes, 0, bytes.Length, WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, channels: 1));
        using var speakers = new WaveOutEvent();
        var ended = new ManualResetEventSlim();
        speakers.PlaybackStopped += (_, _) => ended.Set();
        speakers.Init(stream);
        speakers.Play();
        if (WaitHandle.WaitAny([ended.WaitHandle, stopped.WaitHandle], LongestSound) != 0)
        {
            speakers.Stop();
            ended.Wait(TimeToStop);
        }
    }
}
