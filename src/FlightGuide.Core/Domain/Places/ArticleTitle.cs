using System.Text.RegularExpressions;

namespace FlightGuide.Core.Domain.Places;

/// <summary>A Wikipedia article: its language ("en") and its exact title there.</summary>
public sealed partial record ArticleTitle(string Language, string Title)
{
    public bool IsEnglish => Language == LocalName.English;

    /// <summary>The article's page. A title can name a section of it after a #: "Obervieland#Arsten".</summary>
    public string Link => $"https://{Language}.wikipedia.org/wiki/" + string.Join('#', Title.Replace(' ', '_').Split('#').Select(Uri.EscapeDataString));

    /// <summary>From OpenStreetMap's wikipedia tag, "nl:Kasteel de Haar"; null when the tag has no language in front or is a web address.</summary>
    public static ArticleTitle? FromMapTag(string? tag) =>
        tag is not null && MapTag().Match(tag) is { Success: true } match ? new ArticleTitle(match.Groups["language"].Value, match.Groups["title"].Value) : null;

    /// <summary>The article of a <see cref="Link"/>; null when it is not the address of a Wikipedia article.</summary>
    public static ArticleTitle? FromLink(string link) => PageAddress().Match(link) is { Success: true } match
        ? new ArticleTitle(match.Groups["language"].Value, Uri.UnescapeDataString(match.Groups["title"].Value).Replace('_', ' '))
        : null;

    [GeneratedRegex(@"^https://(?<language>[a-z][a-z-]+)\.wikipedia\.org/wiki/(?<title>.+)$")]
    private static partial Regex PageAddress();

    [GeneratedRegex(@"^(?<language>[a-z][a-z-]+):\s*(?<title>[^/\s].*)$")]
    private static partial Regex MapTag();
}
