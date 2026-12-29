using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

internal sealed class FakeBeeper : IBeeper
{
    public List<int> Beeps { get; } = [];

    public void Beep(int hertz) => Beeps.Add(hertz);
}
