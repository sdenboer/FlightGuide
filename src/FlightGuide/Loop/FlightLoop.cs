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

        var lookups = Enum.GetValues<LookupKind>().Select(kind => new StepLoop($"The {kind} lookup loop", () => LookUpWhenDue(kind), log));
        StepLoop[] loops = [new StepLoop("Reading the sim", ReadTheSim, log), .. lookups];
        log.Write("FlightGuide running.");
        await Task.WhenAll(loops.Select(loop => loop.RunAsync(stop)));
        log.Write("Stopped.");
    }

    private TimeSpan ReadTheSim()
    {
        var started = Stopwatch.StartNew();
        if (!watcher.Tick())
        {
            return WhenSimIsNotRunning;
        }

        var left = ReadEvery - started.Elapsed;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    private TimeSpan LookUpWhenDue(LookupKind kind)
    {
        if (guide.IsLookupDue(kind))
        {
            guide.RunLookup(kind);
        }

        return LookupCheckEvery;
    }
}
