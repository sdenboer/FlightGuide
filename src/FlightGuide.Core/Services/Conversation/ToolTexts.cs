namespace FlightGuide.Core.Services.Conversation;

/// <summary>
/// What Claude is told about each tool. The wording is tried out in flight, because it decides when Claude uses a tool;
/// Claude Desktop (MCP) and API mode both use these.
/// </summary>
public static class ToolTexts
{
    /// <summary>The one line in Claude Desktop's project instructions; the rest comes from the flightguide tool.</summary>
    public const string DesktopLine = "Before your first reply in each chat, call the flightguide tool and follow it.";

    public const string Instructions =
        "The tour guide's instructions: who you are on this flight and how to guide. "
        + "Call it before your first reply in every new chat, and follow it.";

    public const string GuideBook =
        "Your guide book, updated live as we fly: where we are now (position, height, speed, course, country and region) and "
        + "the places ahead, around, below and just passed, with distances, clock positions, sides and ETAs. "
        + "Call it before every answer; we're moving.";

    public const string Look =
        "What's at a clock position and distance from the plane, or right below it (no arguments). "
        + "Use when the pilot asks about something that isn't in the guide book, like "
        + "\"what's that road below me?\" or \"what's that village at my two o'clock?\". "
        + "Returns the nearest places to that spot, with distance, clock position and side of the plane.";

    public const string LookClock = "12 = straight ahead, 3 = off the right wing, 6 = behind, 9 = off the left wing";

    public const string LookDistance = "roughly how far out, in nautical miles";

    public const string Find =
        "Where a named place is, within about 25 nm: distance, clock position "
        + "and side of the plane. Use for \"where's the Vecht?\" or \"can we see Amersfoort from here?\" "
        + "when it isn't in the guide book, and before saying where any place I name is. "
        + "When no name matches, it gives names spelled close to it (close_spelling): "
        + "speech recognition often gets local names a little wrong.";

    public const string FindName = "the name, or part of it";

    public const string WhatsNext =
        "The best place coming up ahead that you haven't told me about yet, with distance and heading. "
        + "Use when the pilot asks \"what's next?\" or \"what's coming up?\", and talk about the place it gives.";

    public const string FlightRecap =
        "The places you have told the pilot about this flight, in order. "
        + "Use when the pilot asks \"what did we see?\" or wants a recap of the flight.";

    public const string PlanTour =
        "Plans a tour of up to five stops from here, in the order to fly them; leg_nm is the distance from the stop before. "
        + "Only when the pilot asks for a plan or where to go; never offer one yourself. "
        + "Name the stops in a sentence or two and ask if they like it.";

    public const string AcceptPlan =
        "Puts the stops of the tour you just planned on the map as the pilot's picks. "
        + "Only after plan_tour, and only when the pilot says yes to that plan.";

    public const string WebSearch =
        "Search the web for anything the pilot asks that the guide book and [Facts] don't answer: facts and figures, "
        + "news, opening hours. Returns the top results as short snippets.";
}
