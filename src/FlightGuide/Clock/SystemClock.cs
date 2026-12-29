using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Clock;

internal sealed class SystemClock : IClock
{
    public DateTimeOffset Now => DateTimeOffset.Now;
}
