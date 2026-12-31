using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Clock;

internal sealed class SystemClock : IClock
{
    public DateTimeOffset Now => DateTimeOffset.Now;

    public void Wait(TimeSpan time) => Thread.Sleep(time);
}
