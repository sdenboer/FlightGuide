using FlightGuide.Core.Ports.Out;
using NAudio.Wave;

namespace FlightGuide.Windows;

/// <summary>
/// One recording of a microphone, in the format Windows gives (usually 32-bit floats, 48 kHz, maybe stereo). It is handed over as mono, 16 kHz.
/// </summary>
internal sealed class Recording
{
    private const int FloatBits = 32;
    private const int ShortBits = 16;

    private readonly Lock gate = new();
    private readonly List<float> samples = [];
    private readonly IWaveIn capture;
    private readonly WaveFormat format;

    public Recording(IWaveIn capture)
    {
        this.capture = capture;
        format = capture.WaveFormat;
        if (format.BitsPerSample is not (FloatBits or ShortBits))
        {
            throw new NotSupportedException($"The microphone records in {format.BitsPerSample} bits, which FlightGuide cannot read.");
        }

        capture.DataAvailable += (_, data) => Collect(data.Buffer, data.BytesRecorded);
    }

    public void Start() => capture.StartRecording();

    public float[] Stop()
    {
        // Outside the lock: this waits for the thread that delivers the sound, and that thread may be waiting for the lock.
        capture.StopRecording();
        capture.Dispose();
        lock (gate)
        {
            return Resample([.. samples]);
        }
    }

    /// <summary>The channels are averaged into one.</summary>
    private void Collect(byte[] buffer, int bytes)
    {
        lock (gate)
        {
            var sampleBytes = format.BitsPerSample / 8;
            var frameBytes = format.Channels * sampleBytes;
            for (var offset = 0; offset + frameBytes <= bytes; offset += frameBytes)
            {
                var sum = 0f;
                for (var channel = 0; channel < format.Channels; channel++)
                {
                    var at = offset + channel * sampleBytes;
                    sum += format.BitsPerSample == FloatBits ? BitConverter.ToSingle(buffer, at) : BitConverter.ToInt16(buffer, at) / (float)short.MaxValue;
                }

                samples.Add(sum / format.Channels);
            }
        }
    }

    /// <summary>Linear interpolation down to Whisper's 16 kHz: plenty for speech.</summary>
    private float[] Resample(float[] audio)
    {
        if (format.SampleRate == ITranscriber.SampleRate || audio.Length == 0)
        {
            return audio;
        }

        var step = (double)format.SampleRate / ITranscriber.SampleRate;
        var resampled = new float[(int)(audio.Length / step)];
        for (var index = 0; index < resampled.Length; index++)
        {
            var position = index * step;
            var before = (int)position;
            var after = Math.Min(before + 1, audio.Length - 1);
            resampled[index] = (float)(audio[before] + (audio[after] - audio[before]) * (position - before));
        }

        return resampled;
    }
}
