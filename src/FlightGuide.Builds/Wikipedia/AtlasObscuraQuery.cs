using System.Globalization;

namespace FlightGuide.Builds.Wikipedia;

/// <summary>One place that has a page on Atlas Obscura, as Wikidata knows it: its number, the page's name in the link, where it is and what it is called.</summary>
internal sealed record AtlasObscuraPlace(string Wikidata, string Slug, double Lat, double Lon, string Label);

/// <summary>
/// What Wikidata gave: the places with a position on Earth, how many items have an Atlas Obscura page at all (with or without a
/// position), and whether every page of the answer came in.
/// </summary>
internal sealed record AtlasObscuraList(IReadOnlyList<AtlasObscuraPlace> Places, int ItemsFound, bool Complete);

/// <summary>
/// Which places are on Atlas Obscura, the guide to curious places. Wikidata keeps the name of each place's Atlas Obscura page
/// (property P7772: "grasberg-mine" for the Grasberg mine), so atlasobscura.com itself is never asked (it refuses programs).
/// About 18,000 items have one; they come in pages of <see cref="PageSize"/>, so no single question gets too heavy.
/// </summary>
internal sealed class AtlasObscuraQuery(WikidataClient wikidata, Action<string> report)
{
    public const int PageSize = 5000;
    private const string LabelPrefix = "PREFIX rdfs: <http://www.w3.org/2000/01/rdf-schema#> ";

    /// <summary>A position on Earth is written "Point(longitude latitude)" (or "POINT(...)"); on the Moon or Mars the globe's own link comes first.</summary>
    private const string PointStart = "Point(";

    public async Task<AtlasObscuraList> PlacesAsync(CancellationToken cancel)
    {
        var places = new List<AtlasObscuraPlace>();
        var items = 0;
        for (var page = 0; ; page++)
        {
            report($"Atlas Obscura: {items:N0} items from Wikidata so far");
            var rows = await wikidata.AskAsync(PageQuery(page), cancel);
            if (rows is null)
            {
                return new AtlasObscuraList(places, items, Complete: false);
            }

            foreach (var row in rows)
            {
                var number = WikidataClient.NumberOf(row.GetValueOrDefault("item"));
                var slug = row.GetValueOrDefault("slug");
                if (number.Length == 0 || string.IsNullOrEmpty(slug))
                {
                    continue;
                }

                items++;
                if (PositionOf(row.GetValueOrDefault("where")) is { } spot)
                {
                    places.Add(new AtlasObscuraPlace(number, slug, spot.Lat, spot.Lon, LabelOf(row, slug)));
                }
            }

            if (rows.Count < PageSize)
            {
                return new AtlasObscuraList(places, items, Complete: true);
            }

            await wikidata.RestAsync(cancel);
        }
    }

    /// <summary>
    /// One page of every item with an Atlas Obscura page (P7772), one row per item: the page's name, a position (P625) when it has
    /// one, and its English name, or else a name in any language. In the order of the items, so the pages do not overlap.
    /// </summary>
    private static string PageQuery(int page) =>
        LabelPrefix
        + "SELECT ?item (SAMPLE(?page) AS ?slug) (SAMPLE(?point) AS ?where) (SAMPLE(?english) AS ?en) (SAMPLE(?other) AS ?any) WHERE {"
        + " ?item wdt:P7772 ?page ."
        + " OPTIONAL { ?item wdt:P625 ?point . }"
        + " OPTIONAL { ?item rdfs:label ?english . FILTER(LANG(?english) = \"en\") }"
        + " OPTIONAL { ?item rdfs:label ?other . }"
        + $" }} GROUP BY ?item ORDER BY ?item LIMIT {PageSize} OFFSET {page * PageSize}";

    /// <summary>"Point(137.1 -4.05)" gives latitude -4.05, longitude 137.1; a point on another globe, or no point, gives null.</summary>
    public static (double Lat, double Lon)? PositionOf(string? point)
    {
        if (point is null || !point.StartsWith(PointStart, StringComparison.OrdinalIgnoreCase) || !point.EndsWith(')'))
        {
            return null;
        }

        var numbers = point[PointStart.Length..^1].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return numbers.Length == 2
               && double.TryParse(numbers[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)
               && double.TryParse(numbers[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
            ? (lat, lon)
            : null;
    }

    /// <summary>The English name; else a name in another language; else the page's name in words ("grasberg-mine" gives "grasberg mine").</summary>
    private static string LabelOf(Dictionary<string, string> row, string slug) =>
        row.GetValueOrDefault("en") is { Length: > 0 } english ? english
        : row.GetValueOrDefault("any") is { Length: > 0 } other ? other
        : slug.Replace('-', ' ');
}
