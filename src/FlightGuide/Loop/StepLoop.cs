namespace FlightGuide.Loop;

/// <summary>Calls a step again and again until stopped, on a thread of its own: a step can take seconds. The step says how long to wait before the next one.</summary>
internal sealed class StepLoop(Func<TimeSpan> step)
{
    public Task RunAsync(CancellationToken stop) => Task.Run(async () =>
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(step(), stop);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }, CancellationToken.None);
}
