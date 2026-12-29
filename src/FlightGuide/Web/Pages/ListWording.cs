namespace FlightGuide.Web.Pages;

/// <summary>How the list of places says things. The Flight page and the toolbar panel show the same places, each in its own words.</summary>
/// <param name="ShortMiles">The number format of a distance below ten miles.</param>
internal sealed record ListWording(string AheadTitle, string Separator, string ShortMiles)
{
    public static ListWording FlightPage { get; } = new("Ahead", ", ", "0.#");

    public static ListWording ToolbarPanel { get; } = new("Ahead now", " · ", "0.0");
}
