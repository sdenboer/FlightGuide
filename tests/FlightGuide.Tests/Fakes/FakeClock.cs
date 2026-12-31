using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>A clock that only moves when the test says so.</summary>
internal sealed class FakeClock : IClock
{
    public double Seconds { get; set; } = 1_000_000.0;

    public DateTimeOffset Now => DateTimeOffset.FromUnixTimeMilliseconds((long)Math.Round(Seconds * 1000));

    public void Wait(TimeSpan time) => Advance(time.TotalSeconds);

    public void Advance(double seconds) => Seconds += seconds;
}
