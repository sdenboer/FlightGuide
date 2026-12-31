namespace FlightGuide.Core.Services.Conversation;

/// <summary>
/// The guide's instructions from the template: lines marked "[desktop] " are only for Claude Desktop, lines marked "[api] " only for API mode.
/// After that marker a line can have a second one: "[normal] " lines are left out of the sassy guide, "[sassy] " lines are only in it.
/// </summary>
public static class InstructionText
{
    private const string DesktopMarker = "[desktop] ";
    private const string ApiMarker = "[api] ";
    private const string NormalMarker = "[normal] ";
    private const string SassyMarker = "[sassy] ";

    private const string Pilot = "{pilot}";

    /// <summary>Claude Desktop has no sassy guide.</summary>
    public static string ForClaudeDesktop(string template, string pilotName = "") =>
        WithName(Tone(For(template, keep: DesktopMarker, drop: ApiMarker), isSassy: false), pilotName);

    public static string ForApi(string template, string pilotName = "", bool isSassy = false) =>
        SourceNames.For(WithName(Tone(For(template, keep: ApiMarker, drop: DesktopMarker), isSassy), pilotName), isSassy);

    /// <summary>A text of one tone, from a template with lines for both.</summary>
    public static string ForTone(string template, bool isSassy) => string.Join('\n', Tone(template.ReplaceLineEndings("\n").Split('\n'), isSassy));

    private static IEnumerable<string> For(string template, string keep, string drop) => Marked(template.ReplaceLineEndings("\n").Split('\n'), keep, drop);

    private static IEnumerable<string> Tone(IEnumerable<string> lines, bool isSassy) =>
        isSassy ? Marked(lines, keep: SassyMarker, drop: NormalMarker) : Marked(lines, keep: NormalMarker, drop: SassyMarker);

    private static IEnumerable<string> Marked(IEnumerable<string> lines, string keep, string drop) => lines
        .Where(line => !line.StartsWith(drop, StringComparison.Ordinal))
        .Select(line => line.StartsWith(keep, StringComparison.Ordinal) ? line[keep.Length..] : line);

    /// <summary>A line with {pilot} is about the pilot's name: it says the name, or is left out when there is none.</summary>
    private static string WithName(IEnumerable<string> lines, string pilotName)
    {
        var named = lines
            .Where(line => pilotName.Length > 0 || !line.Contains(Pilot, StringComparison.Ordinal))
            .Select(line => line.Replace(Pilot, pilotName, StringComparison.Ordinal));
        return string.Join('\n', named).TrimEnd('\n') + "\n";
    }
}
