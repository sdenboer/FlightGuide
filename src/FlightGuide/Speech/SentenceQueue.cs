using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Speech;

/// <summary>
/// Says sentences one after the other. The sound of the next one is made while the one before it is still being said,
/// so there is no silence while Kokoro calculates.
/// </summary>
/// <param name="makeSound">Turns a sentence into sound; takes up to a second.</param>
/// <param name="play">Plays a sound and returns when it has ended, or at once when it is stopped.</param>
internal sealed class SentenceQueue(Func<string, float[]> makeSound, Action<float[], CancellationToken> play, ActivityLog log, IClock clock)
{
    private readonly BlockingCollection<Sentence> toMake = [];
    private readonly BlockingCollection<Sentence> toPlay = new(boundedCapacity: 1);        // a story that is cut off costs little work for nothing
    private readonly Lock gate = new();
    private CancellationTokenSource stop = new();
    private bool hasStarted;
    private int sentencesToSay;
    private int sentencesSoFar;
    private (int Number, SpokenSentence Said)? latest;

    public bool IsBusy => SentencesToSay > 0;

    public int SentencesToSay => Volatile.Read(ref sentencesToSay);

    /// <summary>The sentence that is being played or was played last. Null when nothing was played yet, or after a <see cref="Clear"/>.</summary>
    public SpokenSentence? Latest
    {
        get { lock (gate) { return latest?.Said; } }
    }

    /// <param name="text">What the sound is made of.</param>
    /// <param name="written">The same sentence as the guide wrote it.</param>
    public void Add(string text, string written)
    {
        lock (gate)
        {
            if (!hasStarted)
            {
                hasStarted = true;
                Start(MakeSounds, "Tour guide's voice: making sound");
                Start(PlaySounds, "Tour guide's voice: playing");
            }

            sentencesToSay++;
            sentencesSoFar++;
            toMake.Add(new Sentence(sentencesSoFar, text, written, [], stop.Token));
        }
    }

    /// <summary>Forgets the sentences that wait, and cuts off the one that is being said.</summary>
    public void Clear()
    {
        lock (gate)
        {
            stop.Cancel();
            stop = new CancellationTokenSource();
            sentencesToSay = 0;
            latest = null;
        }
    }

    private static void Start(ThreadStart work, string name) => new Thread(work) { IsBackground = true, Name = name }.Start();

    private void MakeSounds()
    {
        foreach (var sentence in toMake.GetConsumingEnumerable())
        {
            if (sentence.Stopped.IsCancellationRequested)
            {
                log.Detail($"voice: sentence {sentence.Number} not said, stopped before its turn");
                continue;
            }

            try
            {
                toPlay.Add(sentence with { Sound = MakeSound(sentence) });
            }
            catch (Exception problem)
            {
                log.Write($"Tour guide's voice: {problem.Message}");
                log.Failure("Making the sound of a sentence", problem);
                Ended(sentence);
            }
        }
    }

    private float[] MakeSound(Sentence sentence)
    {
        var started = Stopwatch.StartNew();
        var sound = makeSound(sentence.Text);
        log.Detail(string.Create(
            CultureInfo.InvariantCulture,
            $"voice: sentence {sentence.Number}, {sentence.Text.Length} characters: {(double)sound.Length / SoundPlayer.SampleRate:F1} s of sound, made in {started.Elapsed.TotalSeconds:F1} s"));
        return sound;
    }

    private void PlaySounds()
    {
        foreach (var sentence in toPlay.GetConsumingEnumerable())
        {
            try
            {
                if (TryStart(sentence))
                {
                    log.Detail($"voice: sentence {sentence.Number} starts");
                    play(sentence.Sound, sentence.Stopped);
                    log.Detail($"voice: sentence {sentence.Number} {(sentence.Stopped.IsCancellationRequested ? "was cut off" : "ended")}");
                }
            }
            catch (Exception problem)
            {
                log.Write($"Tour guide's voice: {problem.Message}");
                log.Failure("Playing a sentence", problem);
            }
            finally
            {
                Ended(sentence);
            }
        }
    }

    /// <summary>False when it was stopped before its turn.</summary>
    private bool TryStart(Sentence sentence)
    {
        lock (gate)
        {
            if (sentence.Stopped.IsCancellationRequested)
            {
                return false;
            }

            latest = (sentence.Number, new SpokenSentence(sentence.Written, EndedAt: null));
            return true;
        }
    }

    private void Ended(Sentence sentence)
    {
        lock (gate)
        {
            if (sentence.Stopped.IsCancellationRequested)
            {
                return;                                                    // it is no longer counted
            }

            sentencesToSay--;
            if (latest is var (number, said) && number == sentence.Number)
            {
                latest = (number, said with { EndedAt = clock.Now });
            }
        }
    }

    private sealed record Sentence(int Number, string Text, string Written, float[] Sound, CancellationToken Stopped);
}
