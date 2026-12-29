using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Loop;

/// <summary>Drives push-to-talk and the quiet key: looks at the keys about every 20 milliseconds, until stopped.</summary>
internal sealed class PushToTalkLoop(PushToTalk pushToTalk, QuietKey quietKey, ActivityLog log)
{
    private static readonly TimeSpan LookEvery = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan WhenSomethingFails = TimeSpan.FromSeconds(2);

    /// <summary>
    /// In the background from the first step: a microphone found on the window's thread cannot be used on another one, and after the first
    /// wait the steps are on another one.
    /// </summary>
    public Task RunAsync(CancellationToken stop) => Task.Run(() => FollowTheKeyAsync(stop), CancellationToken.None);

    private async Task FollowTheKeyAsync(CancellationToken stop)
    {
        try
        {
            await StepUntilStoppedAsync(stop);
        }
        finally
        {
            pushToTalk.Stop();                     // also after an error: the microphone must not stay muted
        }
    }

    private async Task StepUntilStoppedAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                pushToTalk.Step();
                quietKey.Step(isPickingAKey: pushToTalk.State.Listening);
                await Task.Delay(LookEvery, stop);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ArgumentException problem)
            {
                // A key name in the settings that Windows does not know.
                log.Write($"Push-to-talk stopped: {problem.Message}");
                await Task.Delay(WhenSomethingFails, CancellationToken.None);
            }
        }
    }
}
