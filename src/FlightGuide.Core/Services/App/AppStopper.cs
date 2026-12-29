using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.App;

/// <summary>Lets the page stop FlightGuide.</summary>
public sealed class AppStopper(ActivityLog log)
{
    private readonly CancellationTokenSource stop = new();

    /// <summary>Cancelled when FlightGuide should stop.</summary>
    public CancellationToken StopRequested => stop.Token;

    public void Stop()
    {
        if (stop.IsCancellationRequested)
        {
            return;
        }

        log.Write("Stopping");
        stop.Cancel();
    }
}
