using FlightGuide.Core.Domain.Geography;
using FlightGuide.Sim;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Sim;

public class DemoFlightTests
{
    public static TheoryData<int> Numbers => new(Enumerable.Range(1, DemoRoutes.Numbered.Count));

    [Fact]
    public void Without_demo_there_is_no_demo_route()
    {
        Assert.Null(DemoRoutes.AskedFor(["--no-window"]));
    }

    [Theory]
    [InlineData("--demo")]
    [InlineData("--demo --no-window")]
    [InlineData("--demo 0")]
    [InlineData("--demo 11")]
    public void Without_a_number_that_exists_the_demo_flies_around_Utrecht(string commandLine)
    {
        Assert.Same(DemoRoutes.Utrecht, DemoRoutes.AskedFor(commandLine.Split(' ')));
    }

    [Theory]
    [MemberData(nameof(Numbers))]
    public void A_number_picks_its_own_route(int number)
    {
        Assert.Same(DemoRoutes.Numbered[number - 1], DemoRoutes.AskedFor(["--no-window", "--demo", $"{number}"]));
    }

    [Fact]
    public void There_are_two_flights_at_each_speed()
    {
        Assert.Equal([80.0, 80, 120, 120, 180, 180, 240, 240, 300, 300], DemoRoutes.Numbered.Select(route => route.SpeedKnots).Order());
    }

    [Theory]
    [MemberData(nameof(Numbers))]
    public void The_plane_passes_every_point_and_is_back_in_time(int number)
    {
        var route = DemoRoutes.Numbered[number - 1];
        var clock = new FakeClock();
        var flight = new DemoFlight(route, clock);
        var loopNm = route.Points.Zip(route.Points.Skip(1), EarthMath.DistanceNm).Sum();
        var nmPerSecond = route.SpeedKnots / 3600;
        var flown = new List<LatLon>();

        for (var second = 0; second < loopNm / nmPerSecond; second++)
        {
            clock.Advance(1);
            flown.Add(flight.ReadLatest().Position);
        }

        Assert.Equal(route.Points[0], route.Points[^1]);
        Assert.All(route.Points, point => Assert.InRange(flown.Min(position => EarthMath.DistanceNm(position, point)), 0, nmPerSecond));
        Assert.InRange(EarthMath.DistanceNm(flown[^1], route.Points[0]), 0, 2 * nmPerSecond);
    }

    [Fact]
    public void The_reading_has_the_speed_and_height_of_the_route()
    {
        var route = DemoRoutes.Numbered[2];

        var reading = new DemoFlight(route, new FakeClock()).ReadLatest();

        Assert.Equal(
            (route.SpeedKnots, route.AltitudeFeet, route.HeightAboveGroundFeet),
            (reading.SpeedKnots, reading.AltitudeFeet, reading.HeightAboveGroundFeet));
    }
}
