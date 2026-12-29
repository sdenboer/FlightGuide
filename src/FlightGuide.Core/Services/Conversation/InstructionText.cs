namespace FlightGuide.Core.Services.Conversation;

/// <summary>
/// The guide's instructions from the template: lines marked "[desktop] " are only for Claude Desktop, lines marked "[api] " only for API mode.
/// </summary>
public static class InstructionText
{
    private const string DesktopMarker = "[desktop] ";
    private const string ApiMarker = "[api] ";

    private const string Pilot = "{pilot}";

    /// <summary>A line with {pilot} is about the pilot's name: it says the name, or is left out when there is none.</summary>
    public static string ForClaudeDesktop(string template, string pilotName = "") => For(template, keep: DesktopMarker, drop: ApiMarker, pilotName);

    public static string ForApi(string template, string pilotName = "") => For(template, keep: ApiMarker, drop: DesktopMarker, pilotName);

    private static string For(string template, string keep, string drop, string pilotName)
    {
        var kept = template.ReplaceLineEndings("\n").Split('\n')
            .Where(line => !line.StartsWith(drop, StringComparison.Ordinal))
            .Select(line => line.StartsWith(keep, StringComparison.Ordinal) ? line[keep.Length..] : line)
            .Where(line => pilotName.Length > 0 || !line.Contains(Pilot, StringComparison.Ordinal))
            .Select(line => line.Replace(Pilot, pilotName, StringComparison.Ordinal));
        return string.Join('\n', kept).TrimEnd('\n') + "\n";
    }
}
