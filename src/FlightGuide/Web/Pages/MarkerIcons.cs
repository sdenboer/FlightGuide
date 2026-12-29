using System.Text.Json;

namespace FlightGuide.Web.Pages;

/// <summary>
/// The icon of a kind of place as a picture: a round badge, a pin or a small dot. The drawings are in markers.js, which the panel in the
/// sim uses too.
/// </summary>
internal static class MarkerIcons
{
    private const string ListStart = "const MARKERS = ";

    private static readonly MarkerDrawing Unknown = new(
        "#6b7280",
        """<path d="M9 11a3 3 0 1 0 6 0a3 3 0 0 0-6 0"/><path d="M17.657 16.657l-4.243 4.243a2 2 0 0 1-2.827 0l-4.244-4.243a8 8 0 1 1 11.314 0z"/>""");

    private static readonly Lazy<Dictionary<string, MarkerDrawing>> Drawings = new(ReadDrawings);

    public static IResult Read(string look, string filter) => Results.Text(Svg(look, filter), "image/svg+xml");

    public static string Svg(string look, string filter)
    {
        var drawing = Drawings.Value.GetValueOrDefault(filter, Unknown);
        return look switch
        {
            "dot" => $"""
                <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><circle cx="12" cy="12" r="8.5" fill="{drawing.C}" stroke="#fff" stroke-width="2.5"/></svg>
                """,
            "pin" => $"""
                <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 80"><path d="M32 77C32 77 4 49 4 31A28 28 0 1 1 60 31C60 49 32 77 32 77Z" fill="{drawing.C}" stroke="#fff" stroke-width="3" stroke-linejoin="round"/>{Icon(drawing, "translate(18.80 17.80) scale(1.1)")}</svg>
                """,
            _ => $"""
                <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64"><circle cx="32" cy="32" r="29" fill="{drawing.C}" stroke="#fff" stroke-width="3"/>{Icon(drawing, "translate(17.60 17.60) scale(1.2)")}</svg>
                """,
        };
    }

    private static string Icon(MarkerDrawing drawing, string place) =>
        $"""<g transform="{place}" fill="none" stroke="#fff" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">{drawing.P}</g>""";

    private static Dictionary<string, MarkerDrawing> ReadDrawings()
    {
        using var file = new StreamReader(typeof(MarkerIcons).Assembly.GetManifestResourceStream("FlightGuide.Web/markers.js")!);
        var list = file.ReadToEnd().Split('\n').First(line => line.StartsWith(ListStart, StringComparison.Ordinal));
        return JsonSerializer.Deserialize<Dictionary<string, MarkerDrawing>>(list[ListStart.Length..].Trim().TrimEnd(';'), JsonSerializerOptions.Web)!;
    }

    /// <summary>The names in markers.js: C is the colour, P the lines of the drawing.</summary>
    private sealed record MarkerDrawing(string C, string P);
}
