using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Tests.Geography;

/// <summary>The line of a flight plan: how far along it a place is, and how far you are.</summary>
public class FlightRouteTests
{
    private static readonly LatLon Start = new(52, 5);
    private static readonly LatLon Corner = EarthMath.Project(Start, 90, 60);
    private static readonly LatLon End = EarthMath.Project(Corner, 0, 40);

    private readonly FlightRoute route = new([Start, Corner, End]);

    [Fact]
    public void Its_length_is_that_of_all_legs() => Assert.Equal(100, route.LengthNm, tolerance: 0.01);

    [Fact]
    public void A_place_is_as_far_along_as_the_closest_spot_of_the_line()
    {
        var beside = EarthMath.Project(EarthMath.Project(Corner, 0, 10), 90, 4);

        Assert.Equal(70, route.AlongNm(beside, withinNm: 5)!.Value, tolerance: 0.1);
        Assert.Null(route.AlongNm(beside, withinNm: 3));
    }

    [Fact]
    public void Before_the_start_and_past_the_end_the_distance_to_that_point_counts()
    {
        Assert.Equal(0, route.AlongNm(EarthMath.Project(Start, 270, 4), withinNm: 5));
        Assert.Null(route.AlongNm(EarthMath.Project(End, 0, 6), withinNm: 5));
    }

    [Fact]
    public void A_long_leg_follows_the_globe()
    {
        LatLon amsterdam = new(52.3, 4.8), newYork = new(40.6, -73.8);
        var halfway = EarthMath.Project(amsterdam, EarthMath.Bearing(amsterdam, newYork), EarthMath.DistanceNm(amsterdam, newYork) / 2);

        var ocean = new FlightRoute([amsterdam, newYork]);

        Assert.Equal(ocean.LengthNm / 2, ocean.AlongNm(halfway, withinNm: 1)!.Value, tolerance: 1);
    }

    [Fact]
    public void On_a_round_trip_the_next_point_tells_whether_you_are_on_the_way_back()
    {
        var there = EarthMath.Project(Start, 90, 60);
        var roundTrip = new FlightRoute([Start, there, Start]);
        var plane = EarthMath.Project(Start, 90, 20);

        Assert.Equal(20, roundTrip.ProgressNm(plane, next: 1), tolerance: 0.1);
        Assert.Equal(100, roundTrip.ProgressNm(plane, next: 2), tolerance: 0.1);
        Assert.Equal(0, roundTrip.ProgressNm(plane, next: 0));
        Assert.Equal(20, roundTrip.ProgressNm(plane, next: null), tolerance: 0.1);
    }

    [Fact]
    public void The_boxes_hold_every_place_close_to_the_line()
    {
        var boxes = route.BoxesAround(5).ToList();

        for (var nm = 0; nm < 60; nm++)
        {
            var spot = EarthMath.Project(EarthMath.Project(Start, 90, nm), 180, 4.9);
            Assert.Contains(boxes, box => spot.Latitude >= box.MinLatitude && spot.Latitude <= box.MaxLatitude && spot.Longitude >= box.MinLongitude && spot.Longitude <= box.MaxLongitude);
        }
    }
}
