using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>A sim that is running or not, as the test says.</summary>
internal sealed class FakeFlightSource : IFlightSource
{
    public FlightReading? Sample { get; set; }

    public FlightReading ReadLatest() => Sample ?? throw new SimNotAvailableException("MSFS is not running");
}
