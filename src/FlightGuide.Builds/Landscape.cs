using System.Text.Json;

namespace FlightGuide.Builds;

/// <summary>A desert, a mountain range or another landscape from Natural Earth's geography regions.</summary>
internal sealed record Landscape(string Wikidata, GeoJsonOutline Outline)
{
    /// <summary>What Natural Earth has in the same file, but is no landscape.</summary>
    private static readonly HashSet<string> OtherKinds = ["Continent", "Island", "Island group", "Lake", "Dragons-be-here"];

    /// <summary>Of these kinds the most prominent ones are half a continent, such as Siberia, Scandinavia and the Indian subcontinent.</summary>
    private static readonly HashSet<string> KindsOfHalfContinents = ["Geoarea", "Pen/cape", "Isthmus"];

    private const int MostProminent = 1;

    /// <summary>The landscapes that have a Wikidata number, the smallest first.</summary>
    public static IReadOnlyList<Landscape> In(JsonElement geoJson)
    {
        var landscapes = new List<Landscape>();
        foreach (var feature in geoJson.GetProperty("features").EnumerateArray())
        {
            var info = feature.GetProperty("properties");
            var number = info.GetProperty("WIKIDATAID").GetString() ?? "";
            var isWanted = WikidataClient.IsNumber(number)
                && IsLandscape(info.GetProperty("FEATURECLA").GetString()!, info.GetProperty("SCALERANK").GetInt32());
            if (isWanted && GeoJsonOutline.Of(feature) is { } outline)
            {
                landscapes.Add(new Landscape(number, outline));
            }
        }

        return [.. landscapes.OrderBy(landscape => landscape.Outline.Size())];
    }

    private static bool IsLandscape(string kind, int prominence) =>
        !OtherKinds.Contains(kind) && !(prominence == MostProminent && KindsOfHalfContinents.Contains(kind));
}
