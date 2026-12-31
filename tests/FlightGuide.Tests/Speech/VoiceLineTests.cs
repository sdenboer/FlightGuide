using FlightGuide.Speech;

namespace FlightGuide.Tests.Speech;

public class VoiceLineTests
{
    private const float Hiss = 0.1f;
    private const float Static = 0.2f;

    private int sentencesToSay;

    [Fact]
    public void Between_sentences_you_hear_the_hiss_and_after_the_last_one_the_ending()
    {
        sentencesToSay = 2;
        var line = new VoiceLine(() => sentencesToSay);

        Assert.True(line.TrySay([1, 1], [Hiss], [Static]));
        Assert.Equal([1, 1, Hiss, Hiss], Read(line, 4));
        Assert.True(line.IsWaiting);

        sentencesToSay = 1;
        Assert.Equal([Hiss], Read(line, 1));
        Assert.True(line.TrySay([2, 2], [Hiss], [Static]));
        Assert.Equal([2, 2, Static], Read(line, 4));
        Assert.Empty(Read(line, 4));
    }

    [Fact]
    public void It_closes_when_the_sentences_to_come_are_cancelled()
    {
        sentencesToSay = 2;
        var line = new VoiceLine(() => sentencesToSay);
        line.TrySay([1], [Hiss], [Static]);
        Read(line, 2);

        sentencesToSay = 0;

        Assert.Empty(Read(line, 4));
        Assert.False(line.TrySay([2], [Hiss], [Static]));
    }

    private static float[] Read(VoiceLine line, int samples)
    {
        var bytes = new byte[samples * sizeof(float)];
        var read = new float[line.Read(bytes, 0, bytes.Length) / sizeof(float)];
        Buffer.BlockCopy(bytes, 0, read, 0, read.Length * sizeof(float));
        return read;
    }
}
