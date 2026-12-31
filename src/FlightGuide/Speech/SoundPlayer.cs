using NAudio.Wave;

namespace FlightGuide.Speech;

/// <summary>Plays Kokoro's sound on the Windows default speakers. They stay open until the last sentence has ended.</summary>
/// <param name="sentencesToSay">How many sentences are left, with the one that is being played.</param>
internal sealed class SoundPlayer(Func<int> sentencesToSay)
{
    public const int SampleRate = 24_000;

    private static readonly TimeSpan LongestSound = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan TimeToStop = TimeSpan.FromSeconds(1);

    private OpenLine? open;

    /// <summary>Returns when the sentence has ended, or at once when it is stopped. After the last sentence it also plays the ending.</summary>
    /// <param name="sentence">The sound of the sentence.</param>
    /// <param name="waiting">What you hear until the next sentence, over and over. Not empty.</param>
    /// <param name="ending">What you hear after the last sentence.</param>
    /// <param name="stopped">Cuts the sentence off.</param>
    public void Play(float[] sentence, float[] waiting, float[] ending, CancellationToken stopped)
    {
        if (sentence.Length == 0)
        {
            return;
        }

        if (open is null || !open.Line.TrySay(sentence, waiting, ending))
        {
            Close();
            open = Open(sentence, waiting, ending);
        }

        var sentenceIsOver = WaitHandle.WaitAny([open.Line.SentenceOver, open.Ended.WaitHandle, stopped.WaitHandle], LongestSound) == 0;
        if (sentenceIsOver && open.Line.IsWaiting)
        {
            return;
        }

        if (sentenceIsOver)
        {
            WaitHandle.WaitAny([open.Ended.WaitHandle, stopped.WaitHandle], LongestSound);
        }

        Close();
    }

    private OpenLine Open(float[] sentence, float[] waiting, float[] ending)
    {
        var line = new VoiceLine(sentencesToSay);
        line.TrySay(sentence, waiting, ending);
        var speakers = new WaveOutEvent();
        var ended = new ManualResetEventSlim();
        speakers.PlaybackStopped += (_, _) => ended.Set();
        speakers.Init(line);
        speakers.Play();
        return new OpenLine(line, speakers, ended);
    }

    private void Close()
    {
        if (open is null)
        {
            return;
        }

        open.Speakers.Stop();
        open.Ended.Wait(TimeToStop);
        open.Speakers.Dispose();
        open = null;
    }

    private sealed record OpenLine(VoiceLine Line, WaveOutEvent Speakers, ManualResetEventSlim Ended);
}
