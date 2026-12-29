using FlightGuide.Core.Domain.Flight;

namespace FlightGuide.Core.Ports.Out;

/// <summary>Where flight samples come from: MSFS through SimConnect, or the demo flight.</summary>
public interface IFlightSource
{
    /// <summary>The latest sample.</summary>
    /// <exception cref="SimNotAvailableException">The sim is not running (yet).</exception>
    FlightReading ReadLatest();
}
