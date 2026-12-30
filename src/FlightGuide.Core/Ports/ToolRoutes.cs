namespace FlightGuide.Core.Ports;

/// <summary>
/// The address of FlightGuide's page and the routes Claude Desktop's tools program asks. The app answers them and
/// FlightGuide.ClaudeTools forwards to them, so both sides read them from here.
/// </summary>
public static class ToolRoutes
{
    public const int PagePort = 47801;

    public const string GuideBook = "/api/tools/guide-book";

    public const string Look = "/api/tools/look";

    public const string Find = "/api/tools/find";

    /// <summary>The guide's instructions for Claude Desktop, fresh from the template.</summary>
    public const string Instructions = "/api/tools/instructions";

    /// <summary>Claude Desktop's tools program says it started (so "Ready to fly?" can tell they are set up).</summary>
    public const string Hello = "/api/tools/hello";
}
