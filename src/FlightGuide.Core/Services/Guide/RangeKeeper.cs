using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>
/// The ranges that follow the flight: the speed and the height above ground of the last 90 seconds in the air (so a gust or a dip does
/// not move anything), and a range only changes when it is more than 10% off, so places do not flicker in and out of the lists.
/// </summary>
internal sealed class RangeKeeper
{
    private const double SmoothingSeconds = 90;
    private const double WorthChanging = 0.10;

    private readonly Queue<(double Seconds, double Knots, double Feet)> samples = new();

    /// <summary>The ranges now; null until the plane has been in the air.</summary>
    public FlightRanges? InUse { get; private set; }

    public void Forget()
    {
        samples.Clear();
        InUse = null;
    }

    public void Record(FlightReading plane, double nowSeconds)
    {
        if (plane.OnGround)
        {
            return;
        }

        samples.Enqueue((nowSeconds, plane.SpeedKnots, plane.HeightAboveGroundFeet));
        while (nowSeconds - samples.Peek().Seconds > SmoothingSeconds)
        {
            samples.Dequeue();
        }

        var target = FlightRanges.ForFlight(samples.Average(sample => sample.Knots), samples.Average(sample => sample.Feet));
        InUse = InUse is null ? target : InUse.MovedTowards(target, WorthChanging);
    }
}
