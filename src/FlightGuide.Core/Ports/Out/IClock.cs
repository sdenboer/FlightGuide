namespace FlightGuide.Core.Ports.Out;

/// <summary>The current time, so the core never reads the system clock and tests can fake it.</summary>
public interface IClock
{
    DateTimeOffset Now { get; }
}
