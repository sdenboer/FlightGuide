using FlightGuide.Sim;

namespace FlightGuide.Tests.Sim;

public class SimPositionTests
{
    [Theory]
    [InlineData(0.0, 0.0, true)]
    [InlineData(0.0004, 0.0013, true)]          // what MSFS sends in its menus
    [InlineData(-0.00001, 90.0003, true)]       // and what it sent there on 29 December 2026
    [InlineData(23.8, 90.4, false)]             // Dhaka, also at 90 degrees east
    [InlineData(52.09, 5.12, false)]
    [InlineData(0.1, 32.4, false)]              // on the equator, in Uganda
    [InlineData(51.5, 0.0, false)]              // on the zero meridian, in London
    public void The_spots_of_the_menus_are_no_position(double latitude, double longitude, bool isNoPosition) =>
        Assert.Equal(isNoPosition, MsfsFlightSource.IsNoPosition(latitude, longitude));
}
