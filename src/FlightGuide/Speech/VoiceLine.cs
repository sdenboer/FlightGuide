using NAudio.Wave;

namespace FlightGuide.Speech;

/// <summary>
/// What the speakers get while the guide talks: the sentences, what you hear between them, and what you hear after the last one.
/// The line stays open between sentences, so the hiss of an intercom or a radio does not drop out.
/// </summary>
/// <param name="sentencesToSay">How many sentences are left, with the one that is being said.</param>
internal sealed class VoiceLine(Func<int> sentencesToSay) : IWaveProvider
{
    private readonly Lock gate = new();
    private readonly AutoResetEvent sentenceOver = new(initialState: false);
    private Phase phase = Phase.Waiting;
    private float[] current = [];
    private float[] waiting = [];
    private float[] ending = [];
    private int position;                                                      // in bytes, like everything the speakers ask for

    private enum Phase
    {
        Sentence,
        Waiting,
        Ending,
        Closed,
    }

    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(SoundPlayer.SampleRate, channels: 1);

    /// <summary>Is set when the speakers have taken the whole sentence.</summary>
    public WaitHandle SentenceOver => sentenceOver;

    public bool IsWaiting
    {
        get { lock (gate) { return phase == Phase.Waiting; } }
    }

    /// <summary>False when the line has closed: the sentence then needs a new one.</summary>
    /// <param name="sentence">The sound of the sentence.</param>
    /// <param name="whileWaiting">What you hear until the next sentence, over and over. Not empty.</param>
    /// <param name="afterTheLast">What you hear when there is no next sentence.</param>
    public bool TrySay(float[] sentence, float[] whileWaiting, float[] afterTheLast)
    {
        lock (gate)
        {
            if (phase is Phase.Ending or Phase.Closed)
            {
                return false;
            }

            waiting = whileWaiting;
            ending = afterTheLast;
            Start(Phase.Sentence, sentence);
            return true;
        }
    }

    public int Read(byte[] buffer, int offset, int count)
    {
        lock (gate)
        {
            if (phase == Phase.Waiting && sentencesToSay() == 0)               // the sentences that were still to come are cancelled
            {
                phase = Phase.Closed;
            }

            var bytes = 0;
            while (bytes < count && phase != Phase.Closed)
            {
                bytes += ReadCurrent(buffer, offset + bytes, count - bytes);
                if (position == Buffer.ByteLength(current))
                {
                    StartNext();
                }
            }

            return bytes;
        }
    }

    private int ReadCurrent(byte[] buffer, int offset, int count)
    {
        var bytes = Math.Min(count, Buffer.ByteLength(current) - position);
        Buffer.BlockCopy(current, position, buffer, offset, bytes);
        position += bytes;
        return bytes;
    }

    private void StartNext()
    {
        switch (phase)
        {
            case Phase.Sentence when sentencesToSay() > 1:
                Start(Phase.Waiting, waiting);
                sentenceOver.Set();
                break;
            case Phase.Sentence:
                Start(Phase.Ending, ending);
                sentenceOver.Set();
                break;
            case Phase.Waiting:
                Start(Phase.Waiting, waiting);
                break;
            default:
                phase = Phase.Closed;
                break;
        }
    }

    private void Start(Phase next, float[] sound)
    {
        phase = next;
        current = sound;
        position = 0;
    }
}
