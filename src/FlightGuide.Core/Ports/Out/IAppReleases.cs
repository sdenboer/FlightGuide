namespace FlightGuide.Core.Ports.Out;

/// <summary>The versions of FlightGuide that are online.</summary>
public interface IAppReleases
{
    /// <summary>The newest version, or null when this is the newest. Throws when it cannot find out.</summary>
    string? NewerVersion();
}
