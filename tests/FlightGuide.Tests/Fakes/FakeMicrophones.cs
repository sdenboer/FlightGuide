using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

internal sealed class FakeMicrophones : IMicrophones
{
    public List<FakeMicrophone> Connected { get; } = [];

    public IReadOnlyList<string> Names() => Connected.Select(mic => mic.Name).ToList();

    public IMicrophone? Find(string name)
    {
        return Connected.FirstOrDefault(mic => name.Length > 0 && mic.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
               ?? Connected.FirstOrDefault();
    }
}

internal sealed class FakeMicrophone(string name, double volume = 1.0) : IMicrophone
{
    public string Name => name;

    public double Volume { get; private set; } = volume;

    public bool IsSilent { get; private set; }

    /// <summary>What goes wrong when it is muted or opened, or null.</summary>
    public Exception? Problem { get; set; }

    public bool WasSilenced { get; private set; }

    public void Silence(bool silent, double volumeWhenOpen)
    {
        if (Problem is not null)
        {
            throw Problem;
        }

        IsSilent = silent;
        WasSilenced |= silent;
        Volume = silent ? 0 : volumeWhenOpen;
    }

    public bool IsSameAs(IMicrophone other) => other == this;
}
