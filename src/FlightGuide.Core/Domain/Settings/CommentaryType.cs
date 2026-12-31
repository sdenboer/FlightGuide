namespace FlightGuide.Core.Domain.Settings;

/// <summary>Something you can have the guide tell now, with a hotkey. One more in <see cref="All"/> is all it takes to add one.</summary>
/// <param name="Id">The name of its key in the settings file.</param>
/// <param name="Label">Its name on the page.</param>
/// <param name="Sights">It can be a place you can see.</param>
/// <param name="Stories">It can be a story from the area, when there is no such place.</param>
public sealed record CommentaryType(string Id, string Label, bool Sights, bool Stories)
{
    public static IReadOnlyList<CommentaryType> All { get; } =
    [
        new("random", "Surprise Me", Sights: true, Stories: true),
        new("sights", "Point Out a Sight", Sights: true, Stories: false),
        new("stories", "Tell a Story", Sights: false, Stories: true),
    ];

    /// <summary>These settings when you ask for it: only what this type tells about, and without the pauses.</summary>
    public GuideSettings ToTellNow(GuideSettings settings) => settings with
    {
        SpeaksUp = Sights,
        Stories = Stories,
        SpeaksUpSeconds = 0,
        LesserKnownAfterSeconds = 0,
        StoryAfterSeconds = 0,
    };
}
