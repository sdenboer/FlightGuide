using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Tests.Geography;

/// <summary>The side of the plane in words.</summary>
public class SidesTests
{
    private static readonly LatLon Here = new(52.0, 5.0);

    [Theory]
    [InlineData(0, "ahead")]
    [InlineData(45, "ahead on the right")]
    [InlineData(90, "right")]
    [InlineData(135, "behind on the right")]
    [InlineData(180, "behind")]
    [InlineData(225, "behind on the left")]
    [InlineData(270, "left")]
    [InlineData(315, "ahead on the left")]
    public void Each_side_is_an_eighth_of_the_circle(double middle, string side)
    {
        Assert.Equal([side, side, side], new[] { middle - 22.4, middle, middle + 22.4 }.Select(Sides.Of));
        Assert.NotEqual(side, Sides.Of(middle - 22.6));
        Assert.NotEqual(side, Sides.Of(middle + 22.6));
    }

    [Theory]
    [InlineData(22.5)]
    [InlineData(67.5)]
    [InlineData(112.5)]
    [InlineData(157.5)]
    public void On_a_border_left_and_right_are_mirrored(double border)
    {
        Assert.Equal(Sides.Of(border).Replace("right", "left"), Sides.Of(-border));
    }

    [Theory]
    [InlineData(350, 10, "ahead")]                           // the nose is just left of north, the place just right of it
    [InlineData(10, 350, "ahead")]
    [InlineData(350, 80, "right")]
    [InlineData(10, 280, "left")]
    [InlineData(1, 181, "behind")]
    public void The_side_is_right_across_north(double heading, double bearing, string side)
    {
        Assert.Equal(side, Flying(heading).See(EarthMath.Project(Here, bearing, 3)).Side);
    }

    [Theory]
    [InlineData(0.05, "right below")]
    [InlineData(0.2, "right")]
    public void Very_close_is_right_below(double distanceNm, string side)
    {
        Assert.Equal(side, Flying(0).See(EarthMath.Project(Here, 90, distanceNm)).Side);
    }

    [Fact]
    public void Inside_the_outline_of_a_place_it_is_right_below_however_far_its_corners_are()
    {
        LatLon[] lake = [new(51.9, 4.9), new(51.9, 5.1), new(52.1, 5.1), new(52.1, 4.9), new(51.9, 4.9)];

        Assert.Equal("right below", Flying(0).SeeClosest(lake).Side);
    }

    private static FlightReading Flying(double heading) => new(Here.Latitude, Here.Longitude, 1500, 1500, heading, heading, 95, OnGround: false);
}
