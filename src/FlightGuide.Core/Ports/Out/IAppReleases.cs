namespace FlightGuide.Core.Ports.Out;

/// <summary>The versions of FlightGuide that are online. Every method throws when it does not work.</summary>
public interface IAppReleases
{
    /// <summary>The newest version, or null when this is the newest. Also null for a FlightGuide that cannot replace itself, such as one built from the source.</summary>
    string? NewerVersion();

    /// <summary>Downloads the version that <see cref="NewerVersion"/> found, and says how many percent there is. Nothing is replaced yet.</summary>
    void Download(Action<int> report);

    /// <summary>Has the downloaded version put in place, and started, as soon as this FlightGuide has stopped.</summary>
    void InstallAfterStop();
}
