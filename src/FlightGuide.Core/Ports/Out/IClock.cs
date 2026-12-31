namespace FlightGuide.Core.Ports.Out;

/// <summary>The current time, so the core never reads the system clock or sleeps, and tests can fake it.</summary>
public interface IClock
{
    DateTimeOffset Now { get; }

    void Wait(TimeSpan time);
}
