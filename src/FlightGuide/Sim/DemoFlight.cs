using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Sim;

/// <summary>
/// A simulated flight that goes round and round one of the <see cref="DemoRoutes"/>, at one speed and height.
/// For trying FlightGuide without MSFS.
/// </summary>
internal sealed class DemoFlight : IFlightSource
{
    private const double CrosswindCrabDegrees = 4;
    private const double WeaveDegrees = 6;
    private const double WeaveSeconds = 9;

    private readonly DemoRoute route;
    private readonly IClock clock;
    private int leg;
    private LatLon position;
    private DateTimeOffset lastTime;

    public DemoFlight(DemoRoute route, IClock clock)
    {
        this.route = route;
        position = route.Points[0];
        this.clock = clock;
        lastTime = clock.Now;
    }

    public FlightReading ReadLatest()
    {
        var now = clock.Now;
        FlyAlongTheRoute(route.SpeedKnots * (now - lastTime).TotalSeconds / 3600);
        lastTime = now;

        var track = EarthMath.Bearing(position, route.Points[leg + 1]);
        var weave = WeaveDegrees * Math.Sin(now.ToUnixTimeMilliseconds() / 1000.0 / WeaveSeconds);
        return new FlightReading(
            position.Latitude, position.Longitude, route.AltitudeFeet, route.HeightAboveGroundFeet,
            HeadingDegrees: (track + weave + CrosswindCrabDegrees + 360) % 360,
            TrackDegrees: (track + weave + 360) % 360,
            route.SpeedKnots, OnGround: false);
    }

    private void FlyAlongTheRoute(double distanceNm)
    {
        while (distanceNm > 0)
        {
            var target = route.Points[leg + 1];
            var toTarget = EarthMath.DistanceNm(position, target);
            if (toTarget > distanceNm)
            {
                position = EarthMath.Project(position, EarthMath.Bearing(position, target), distanceNm);
                return;
            }

            position = target;
            distanceNm -= toTarget;
            leg++;
            if (leg == route.Points.Count - 1)
            {
                leg = 0;
                position = route.Points[0];
                return;
            }
        }
    }
}
