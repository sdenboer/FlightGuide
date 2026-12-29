using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.App;

/// <summary>Knows whether there is a newer FlightGuide. The pilot downloads it: a program that replaces itself is stopped by virus scanners.</summary>
public sealed class AppUpdate(IAppReleases releases, ActivityLog log)
{
    /// <summary>"1.2.0". Null: this is the newest one, or it is not known yet.</summary>
    public string? NewVersion { get; private set; }

    /// <summary>Looks online. Without internet there is just no update to show.</summary>
    public void Check()
    {
        try
        {
            NewVersion = releases.NewerVersion();
        }
        catch (Exception problem)
        {
            log.Failure("Looking for a new version", problem);
            return;
        }

        if (NewVersion is not null)
        {
            log.Write($"FlightGuide {NewVersion} is available");
        }
    }
}
