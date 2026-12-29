using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>Releases that do whatever the test says.</summary>
internal sealed class FakeAppReleases : IAppReleases
{
    public Func<string?> Newer { get; set; } = () => null;

    public Action<Action<int>> Work { get; set; } = _ => { };

    public bool IsInstallAsked { get; private set; }

    public string? NewerVersion() => Newer();

    public void Download(Action<int> report) => Work(report);

    public void InstallAfterStop() => IsInstallAsked = true;
}
