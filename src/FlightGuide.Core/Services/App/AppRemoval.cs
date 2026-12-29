using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.App;

/// <summary>
/// Removes what FlightGuide put on this PC outside its own folder, and stops it. The data folder is in use until then, so that goes last
/// (Program.cs). The pilot deletes the folder with the program.
/// </summary>
/// <param name="keyNames">The names the API keys are stored under.</param>
/// <param name="isPossible">False for a FlightGuide built from the source: its data folder can have databases that took days to build.</param>
public sealed class AppRemoval(
    ToolbarAddons addons, ISecretStore secrets, IReadOnlyList<string> keyNames, AppStopper app, ActivityLog log, bool isPossible)
{
    public bool IsPossible => isPossible;

    /// <summary>Whether the data folder must go once FlightGuide has stopped.</summary>
    public bool IsStarted { get; private set; }

    /// <summary>Returns what the pilot must do first, or null when it is going on.</summary>
    public string? Start()
    {
        if (!isPossible)
        {
            throw new InvalidOperationException("Only the FlightGuide from the zip can be removed.");
        }

        foreach (var addon in ToolbarAddon.All.Where(addon => addons.StateOf(addon) != ToolbarAddonState.NotInstalled))
        {
            if (addons.Remove(addon) == ToolbarAddons.CloseTheSimFirst)
            {
                return ToolbarAddons.CloseTheSimFirst;
            }
        }

        foreach (var name in keyNames)
        {
            secrets.Save(name, "");
        }

        log.Write("Removing FlightGuide");
        IsStarted = true;
        app.Stop();
        return null;
    }
}
