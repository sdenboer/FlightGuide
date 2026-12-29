using FlightGuide.Windows;
using NAudio.Wave;

namespace FlightGuide.Tests.Speech;

public class RecordingTests
{
    private static readonly TimeSpan LongEnough = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Sound_that_comes_in_while_you_let_go_is_kept_and_does_not_freeze_the_recording()
    {
        var microphone = new SoundWhileStopping(new WaveFormat(16_000, 16, 1), [0, 64, 0, 64]);
        var recording = new Recording(microphone);
        recording.Start();

        var recorded = await StopAsync(recording);

        Assert.Equal(2, recorded.Length);
        Assert.All(recorded, sample => Assert.Equal(0.5f, sample, 0.001f));
    }

    [Fact]
    public async Task Stereo_at_48_kHz_becomes_mono_at_16_kHz()
    {
        var sixStereoFrames = Enumerable.Repeat(new[] { 0.2f, 0.4f }, 6).SelectMany(frame => frame).SelectMany(BitConverter.GetBytes).ToArray();
        var recording = new Recording(new SoundWhileStopping(WaveFormat.CreateIeeeFloatWaveFormat(48_000, 2), sixStereoFrames));

        var recorded = await StopAsync(recording);

        Assert.Equal(2, recorded.Length);
        Assert.All(recorded, sample => Assert.Equal(0.3f, sample, 0.001f));
    }

    [Fact]
    public void A_format_it_cannot_read_is_refused()
    {
        Assert.Throws<NotSupportedException>(() => new Recording(new SoundWhileStopping(new WaveFormat(48_000, 24, 1), [])));
    }

    /// <summary>With a limit, so a recording that freezes fails its test and does not hold up the others.</summary>
    private static Task<float[]> StopAsync(Recording recording) => Task.Run(recording.Stop).WaitAsync(LongEnough);

    /// <summary>Like NAudio's microphone: sound comes in on a thread of its own, and Dispose waits for that thread. Here the last sound comes in just then.</summary>
    private sealed class SoundWhileStopping(WaveFormat format, byte[] lastSound) : IWaveIn
    {
        public event EventHandler<WaveInEventArgs>? DataAvailable;

        public event EventHandler<StoppedEventArgs>? RecordingStopped;

        public WaveFormat WaveFormat { get; set; } = format;

        public void StartRecording()
        {
        }

        public void StopRecording() => RecordingStopped?.Invoke(this, new StoppedEventArgs());

        public void Dispose()
        {
            var delivery = new Thread(() => DataAvailable?.Invoke(this, new WaveInEventArgs(lastSound, lastSound.Length))) { IsBackground = true };
            delivery.Start();
            delivery.Join();
        }
    }
}
