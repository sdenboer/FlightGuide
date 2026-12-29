using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.App;

/// <summary>Installs and removes FlightGuide's windows in the sim. Both also work while the sim is running.</summary>
public sealed class ToolbarAddons(ISimAddons simAddons, ActivityLog log)
{
    public const string RestartTheSim = "Restart the sim";
    public const string CloseTheSimFirst = "Close the sim first";

    public bool IsSimFound => simAddons.IsSimFound;

    public ToolbarAddonState StateOf(ToolbarAddon addon) => simAddons.StateOf(addon);

    /// <summary>Also updates it. Returns what the pilot must do next, or null.</summary>
    public string? Install(ToolbarAddon addon) => Change(addon, simAddons.Install, "installed");

    /// <summary>Returns what the pilot must do next, or null.</summary>
    public string? Remove(ToolbarAddon addon) => Change(addon, simAddons.Remove, "removed");

    private string? Change(ToolbarAddon addon, Action<ToolbarAddon> change, string whatIsDone)
    {
        try
        {
            change(addon);
        }
        catch (AddonInUseException problem)
        {
            log.Failure($"Toolbar addon {addon.Name}", problem);
            return CloseTheSimFirst;
        }

        log.Write($"Toolbar addon {addon.Name}: {whatIsDone}");
        return simAddons.IsSimRunning ? RestartTheSim : null;
    }
}
