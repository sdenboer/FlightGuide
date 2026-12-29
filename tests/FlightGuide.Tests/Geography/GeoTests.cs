using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Tests.Geography;

public class GeoTests
{
    private static readonly LatLon Start = TestGuide.Start;

    [Fact]
    public void Project_and_distance_agree()
    {
        var there = EarthMath.Project(Start, 45, 10);

        Assert.Equal(10, EarthMath.DistanceNm(Start, there), precision: 3);
        Assert.InRange(EarthMath.Bearing(Start, there), 44.9, 45.1);
    }

    [Theory]
    [InlineData(0, 12)]
    [InlineData(90, 3)]
    [InlineData(-90, 9)]
    [InlineData(185, 6)]
    public void Clock_positions(double relativeDegrees, int expectedHour)
    {
        Assert.Equal(expectedHour, EarthMath.ClockPosition(relativeDegrees));
    }

    [Fact]
    public void Compass_and_angles()
    {
        Assert.Equal("north", EarthMath.Compass(359));
        Assert.Equal("southeast", EarthMath.Compass(135));
        Assert.Equal(20, EarthMath.AngleDifference(10, 350));
        Assert.Equal(-20, EarthMath.AngleDifference(350, 10));
    }

    [Fact]
    public void An_east_west_river_four_miles_north_crosses_a_northbound_track_four_miles_ahead()
    {
        var river = new[] { -2, -1, 0, 1, 2 }.Select(x => EarthMath.Project(EarthMath.Project(Start, 0, 4), 90, x)).ToList();

        var hit = EarthMath.LineHit(Start, 0, river, maxAlongNm: 10, maxWidthNm: 1);

        Assert.NotNull(hit);
        Assert.InRange(hit.Value.AlongNm, 3.95, 4.05);
        Assert.InRange(hit.Value.SidewaysNm, -0.05, 0.05);
        Assert.Null(EarthMath.LineHit(Start, 180, river, maxAlongNm: 10, maxWidthNm: 1));
    }

    [Fact]
    public void Nothing_closer_than_the_minimum_counts_as_ahead()
    {
        var beside = new[] { EarthMath.Project(Start, 80, 0.6) };       // 0.1 nm ahead, 0.6 nm right

        Assert.NotNull(EarthMath.LineHit(Start, 0, beside, maxAlongNm: 3, maxWidthNm: 0.8));
        Assert.Null(EarthMath.LineHit(Start, 0, beside, maxAlongNm: 3, maxWidthNm: 0.8, minAlongNm: 0.3));
    }

    [Fact]
    public void Simple_name_ignores_wikipedia_brackets()
    {
        Assert.Equal(PlaceNames.Simplify("Bee Hive (peak)"), PlaceNames.Simplify("Bee-Hive"));
        Assert.Equal("Bee Hive", PlaceNames.WithoutNote("Bee Hive (peak)"));
        Assert.NotEqual(PlaceNames.Simplify("Bee Hive"), PlaceNames.Simplify("Bridge Mountain"));
    }

    [Fact]
    public void Side_text_says_left_right_or_on_the_line()
    {
        Assert.Equal("on the line", EarthMath.SideText(0.1));
        Assert.Equal("0.4 nm right", EarthMath.SideText(0.4));
        Assert.Equal("1.2 nm left", EarthMath.SideText(-1.2));
    }

    [Fact]
    public void Horizon_from_ten_thousand_feet_is_about_117_miles()
    {
        Assert.InRange(EarthMath.HorizonNm(10000), 116.5, 117.5);
    }

    [Fact]
    public void A_point_inside_a_closed_outline_is_at_distance_zero()
    {
        var lake = new[] { 0, 90, 180, 270 }.Select(bearing => EarthMath.Project(Start, bearing, 0.3)).ToList();
        lake.Add(lake[0]);

        Assert.True(EarthMath.Inside(Start, lake));
        Assert.Equal(0, EarthMath.DistanceToShape(Start, lake));
        Assert.False(EarthMath.Inside(EarthMath.Project(Start, 0, 1), lake));
    }
}
