using System.Diagnostics;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Services.Guide;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Loop;

/// <summary>
/// Drives the tour guide: reads the sim once a second, and runs each lookup on its own thread
/// as soon as it is due. Runs until the token is cancelled.
/// </summary>
internal sealed class FlightLoop(FlightWatcher watcher, ITourGuide guide, ActivityLog log)
{
    private static readonly TimeSpan ReadEvery = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan WhenSimIsNotRunning = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LookupCheckEvery = TimeSpan.FromMilliseconds(200);

    public async Task RunAsync(CancellationToken stop)
    {
        // MSFS must always win the CPU.
        Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;

        var lookups = Enum.GetValues<LookupKind>().Select(kind => Task.Run(() => RunLookupsAsync(kind, stop), CancellationToken.None)).ToList();
        log.Write("FlightGuide running.");
        await ReadTheSimAsync(stop);
        await Task.WhenAll(lookups);
        log.Write("Stopped.");
    }

    private async Task ReadTheSimAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            var started = Stopwatch.StartNew();
            var simIsRunning = watcher.Tick();
            var wait = simIsRunning ? ReadEvery - started.Elapsed : WhenSimIsNotRunning;
            await DelayAsync(wait, stop);
        }
    }

    private async Task RunLookupsAsync(LookupKind kind, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            if (guide.IsLookupDue(kind))
            {
                guide.RunLookup(kind);
            }

            await DelayAsync(LookupCheckEvery, stop);
        }
    }

    private static async Task DelayAsync(TimeSpan time, CancellationToken stop)
    {
        if (time > TimeSpan.Zero)
        {
            await Task.Delay(time, stop).ContinueWith(_ => { }, CancellationToken.None);
        }
    }
}
