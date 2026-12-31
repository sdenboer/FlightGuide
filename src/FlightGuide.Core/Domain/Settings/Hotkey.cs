namespace FlightGuide.Core.Domain.Settings;

/// <summary>A key you choose on the page.</summary>
/// <param name="Label">Its name on the page.</param>
/// <param name="KeyIn">The key or combination in the settings. Empty: there is none.</param>
/// <param name="WithKey">The settings with another key.</param>
/// <param name="WorksWith">Does it do something with these settings? Otherwise the page does not show it.</param>
public sealed record Hotkey(
    string Label, Func<GuideSettings, string> KeyIn, Func<GuideSettings, string, GuideSettings> WithKey, Func<GuideSettings, bool> WorksWith)
{
    public static Hotkey PushToTalk { get; } = new(
        "Push to Talk", settings => settings.PttKey, (settings, key) => settings with { PttKey = key }, settings => settings.UseAi);

    public static Hotkey PauseCommentary { get; } = new(
        "Pause Commentary", settings => settings.QuietKey, (settings, key) => settings with { QuietKey = key }, settings => settings.TalksItself());

    public static IReadOnlyDictionary<CommentaryType, Hotkey> OnDemand { get; } = CommentaryType.All.ToDictionary(type => type, type => new Hotkey(
        type.Label, settings => settings.KeyOf(type), (settings, key) => settings.WithKeyOf(type, key), settings => settings.TalksItself()));

    public static IReadOnlyList<Hotkey> All { get; } = [PushToTalk, PauseCommentary, .. OnDemand.Values];
}
