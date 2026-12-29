using System.Collections.Concurrent;
using System.Globalization;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>Records the pilot while the push-to-talk key is held, and keeps what was said until the guide answers it.</summary>
internal sealed class PilotRecording(IRecorder recorder, ChatTurn conversation, ISettingsStore settings, ActivityLog log, IClock clock)
{
    private readonly ConcurrentQueue<Recorded> waiting = new();
    private volatile bool isTalking;
    private int pressedAt;                                       // the number of the interruption that the latest press was

    public bool IsTalking => isTalking;

    public bool IsWaitingForAnAnswer => !waiting.IsEmpty;

    public void Press()
    {
        log.Detail("push-to-talk: key pressed");
        isTalking = true;                                        // before the interruption: whoever sees that one also sees this
        pressedAt = conversation.Interrupt();                    // pressing the key cuts the guide off
        try
        {
            recorder.Start(settings.Current.MicName);
        }
        catch
        {
            isTalking = false;
            throw;
        }
    }

    public void Release()
    {
        if (isTalking)
        {
            isTalking = false;
            var audio = recorder.Stop();
            waiting.Enqueue(new Recorded(audio, clock.Now, pressedAt));
            log.Detail($"push-to-talk: key released, recorded {LengthOf(audio)}, loudest sound {Loudest(audio)} of full volume");
        }
    }

    /// <summary>The oldest recording that has no answer yet, or null.</summary>
    public Recorded? Next() => waiting.TryDequeue(out var recorded) ? recorded : null;

    public void Forget() => waiting.Clear();

    public static string LengthOf(float[] audio) => string.Create(CultureInfo.InvariantCulture, $"{(double)audio.Length / ITranscriber.SampleRate:F1} s");

    private static string Loudest(float[] audio) => string.Create(CultureInfo.InvariantCulture, $"{audio.Select(Math.Abs).DefaultIfEmpty().Max():P0}");

    /// <param name="AskedAt">The number of the interruption that this press of the key was.</param>
    internal sealed record Recorded(float[] Audio, DateTimeOffset HeardAt, int AskedAt);
}
