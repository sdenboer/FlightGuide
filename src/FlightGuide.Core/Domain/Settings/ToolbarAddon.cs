namespace FlightGuide.Core.Domain.Settings;

/// <summary>A window of FlightGuide in the sim, with a button in the sim's toolbar. Each works without the other.</summary>
/// <param name="Folder">Its name among the sim's add-ons.</param>
/// <param name="Icon">The picture on its button.</param>
public sealed record ToolbarAddon(string Name, string Folder, string Icon)
{
    public static readonly ToolbarAddon Map = new("FG Map", "flightguide-toolbar-panel", "ICON_TOOLBAR_FLIGHTGUIDE");
    public static readonly ToolbarAddon Subtitles = new("FG Subs", "flightguide-toolbar-subtitles", "ICON_TOOLBAR_FLIGHTGUIDE_SUBS");

    public static IReadOnlyList<ToolbarAddon> All { get; } = [Map, Subtitles];
}

public enum ToolbarAddonState
{
    NotInstalled,
    Installed,

    /// <summary>It is there, but it is not the one that came with this FlightGuide.</summary>
    Outdated,
}
