using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Loop;

/// <summary>
/// Calls a step again and again until stopped, on a thread of its own: a step can take seconds. The step says how long to wait before the
/// next one. An error in a step is logged, and a moment later the loop goes on.
/// </summary>
/// <param name="what">What the log calls it.</param>
internal sealed class StepLoop(string what, Func<TimeSpan> step, ActivityLog log)
{
    private static readonly TimeSpan AfterAnError = TimeSpan.FromSeconds(3);

    public Task RunAsync(CancellationToken stop) => RunAsync(stop, AfterAnError);

    /// <param name="afterAnError">Only a test has another one.</param>
    internal Task RunAsync(CancellationToken stop, TimeSpan afterAnError) => Task.Run(async () =>
    {
        while (!stop.IsCancellationRequested)
        {
            var wait = StepSafely(afterAnError);
            await Task.Delay(wait, stop).ContinueWith(_ => { }, CancellationToken.None);
        }
    }, CancellationToken.None);

    private TimeSpan StepSafely(TimeSpan afterAnError)
    {
        try
        {
            return step();
        }
        catch (Exception problem)
        {
            log.Failure(what, problem);
            return afterAnError;
        }
    }
}
