using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace FlightGuide.Articles;

/// <summary>The line under a picture that its licence asks for: "Photo: Jane Doe, CC BY-SA 4.0".</summary>
internal static partial class PictureCredit
{
    /// <summary>Some makers write a whole paragraph about themselves.</summary>
    private const int LongestMaker = 60;

    /// <summary>From Wikipedia's "extmetadata". Null when the picture may not be shown, because the maker or the licence is not known.</summary>
    public static string? Of(JsonNode? metadata)
    {
        var maker = Shortened(PlainText(ValueOf(metadata, "Artist")));
        var licence = PlainText(ValueOf(metadata, "LicenseShortName"));
        var isFreeOfCredit = ValueOf(metadata, "AttributionRequired") == "false";
        if (licence.Length == 0 || (maker.Length == 0 && !isFreeOfCredit))
        {
            return null;
        }

        return maker.Length > 0 ? $"Photo: {maker}, {licence}" : $"Photo: {licence}";
    }

    private static string ValueOf(JsonNode? metadata, string name) => metadata?[name]?["value"]?.ToString() ?? "";

    private static string PlainText(string html)
    {
        var shown = Tag().Replace(HiddenElement().Replace(html, ""), " ");
        return Spaces().Replace(WebUtility.HtmlDecode(shown), " ").Trim();
    }

    private static string Shortened(string maker) => maker.Length > LongestMaker ? maker[..LongestMaker].TrimEnd() + "…" : maker;

    /// <summary>Commons writes "Unknown author" twice, the second time hidden.</summary>
    [GeneratedRegex(@"<(?<tag>\w+)[^>]*display:\s*none[^>]*>.*?</\k<tag>>", RegexOptions.Singleline)]
    private static partial Regex HiddenElement();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
