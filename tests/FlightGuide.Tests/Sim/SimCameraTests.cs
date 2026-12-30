using FlightGuide.Sim;

namespace FlightGuide.Tests.Sim;

public class SimCameraTests
{
    [Theory]
    [InlineData(2, true)]       // cockpit
    [InlineData(3, true)]       // chase
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    [InlineData(0, false)]
    [InlineData(10, false)]
    [InlineData(12, false)]
    [InlineData(15, false)]
    [InlineData(32, false)]
    public void Only_the_views_of_a_flight_count_as_flying(int cameraState, bool isFlying) =>
        Assert.Equal(isFlying, MsfsFlightSource.IsFlightCamera(cameraState));
}
