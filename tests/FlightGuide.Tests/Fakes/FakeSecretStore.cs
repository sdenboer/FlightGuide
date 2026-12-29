using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

internal sealed class FakeSecretStore : ISecretStore
{
    public Dictionary<string, string> Keys { get; } = [];

    public string Load(string name) => Keys.GetValueOrDefault(name, "");

    public void Save(string name, string value) => Keys[name] = value;
}
