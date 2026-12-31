using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Loop;

/// <summary>Drives push-to-talk and the other hotkeys: looks at the keys about every 20 milliseconds, until stopped.</summary>
internal sealed class PushToTalkLoop(PushToTalk pushToTalk, Hotkeys hotkeys, ActivityLog log)
{
    private static readonly TimeSpan LookEvery = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan WhenSomethingFails = TimeSpan.FromSeconds(2);

    /// <summary>
    /// In the background from the first step: a microphone found on the window's thread cannot be used on another one, and after the first
    /// wait the steps are on another one.
    /// </summary>
    public async Task RunAsync(CancellationToken stop)
    {
        await new StepLoop("Push-to-talk", LookAtTheKeys, log).RunAsync(stop);
        pushToTalk.Stop();
    }

    private TimeSpan LookAtTheKeys()
    {
        try
        {
            pushToTalk.Step();
            hotkeys.Step();
            return LookEvery;
        }
        catch (ArgumentException problem)
        {
            // A key name in the settings that Windows does not know.
            log.Write($"Push-to-talk stopped: {problem.Message}");
            return WhenSomethingFails;
        }
        catch
        {
            pushToTalk.Stop();                     // the microphone must not stay muted
            throw;
        }
    }
}
