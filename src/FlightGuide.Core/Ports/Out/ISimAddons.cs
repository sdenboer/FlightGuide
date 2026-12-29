using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Ports.Out;

/// <summary>The add-ons in the sim. With two editions of the sim on this PC, a change is made in both.</summary>
public interface ISimAddons
{
    /// <summary>False when it is not known where the sim keeps its add-ons.</summary>
    bool IsSimFound { get; }

    /// <summary>The sim only looks at its add-ons when it starts.</summary>
    bool IsSimRunning { get; }

    ToolbarAddonState StateOf(ToolbarAddon addon);

    /// <summary>Puts it there, or replaces the one that is there.</summary>
    /// <exception cref="AddonInUseException">The sim is using it. What was there is still whole.</exception>
    void Install(ToolbarAddon addon);

    /// <exception cref="AddonInUseException">The sim is using it. It is still whole.</exception>
    void Remove(ToolbarAddon addon);
}
