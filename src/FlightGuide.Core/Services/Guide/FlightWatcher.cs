using System.Globalization;
using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.Guide;

/// <summary>Reads the sim for the tour guide, and says in the log when MSFS comes and goes.</summary>
public sealed class FlightWatcher(IFlightSource source, ITourGuide guide, ActivityLog log, IClock clock)
{
    private const string SimNotRunningStatus = "sim not running";

    private static readonly TimeSpan LogPositionEvery = TimeSpan.FromMinutes(1);

    /// <summary>Why there is no flight now, or null when there is one.</summary>
    private string? waitingBecause;
    private DateTimeOffset positionLoggedAt;

    /// <summary>Reads the sim once. Returns false when the sim is not running: wait a while before the next try.</summary>
    public bool Tick()
    {
        FlightReading reading;
        try
        {
            reading = source.ReadLatest();
        }
        catch (SimNotAvailableException problem)
        {
            guide.SimNotRunning(SimNotRunningStatus);
            LogWaiting(problem.Message);
            return false;
        }

        guide.Update(reading);
        if (waitingBecause is not null)
        {
            log.Write("connected to MSFS");
            waitingBecause = null;
        }

        LogPosition(reading);
        return true;
    }

    private void LogWaiting(string reason)
    {
        if (waitingBecause is null)
        {
            log.Write($"waiting for MSFS ({reason})");
        }
        else if (waitingBecause != reason)
        {
            log.Detail($"still waiting for MSFS, now: {reason}");
        }

        waitingBecause = reason;
    }

    private void LogPosition(FlightReading plane)
    {
        if (clock.Now - positionLoggedAt < LogPositionEvery)
        {
            return;
        }

        positionLoggedAt = clock.Now;
        log.Detail(string.Create(
            CultureInfo.InvariantCulture,
            $"plane at {plane.Latitude:F4}, {plane.Longitude:F4}, {plane.AltitudeFeet:F0} ft ({plane.HeightAboveGroundFeet:F0} above the ground), "
            + $"{plane.SpeedKnots:F0} kt, heading {plane.HeadingDegrees:F0}, track {plane.TrackDegrees:F0}{(plane.OnGround ? ", on the ground" : "")}"));
    }
}
