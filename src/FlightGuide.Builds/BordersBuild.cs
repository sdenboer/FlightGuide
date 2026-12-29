using System.Text.Json;

namespace FlightGuide.Builds;

/// <summary>
/// Builds regions.json: which country, province or state and landscapes a point is in, from Natural Earth's world maps (public domain).
/// Each region has its names, its Wikidata numbers, whether it is abolished, and its outline. A landscape has only its number and outline.
/// </summary>
internal sealed class BordersBuild(HttpClient http, WikidataClient wikidata, string downloadPath, string outputPath, Action<string> report)
{
    public const string Url = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/ne_10m_admin_1_states_provinces.geojson";

    /// <summary>The provinces do not say the number of their country.</summary>
    public const string CountriesUrl = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/ne_10m_admin_0_countries.geojson";

    /// <summary>Deserts, mountain ranges, plains and so on.</summary>
    public const string LandscapesUrl = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/ne_10m_geography_regions_polys.geojson";

    public async Task RunAsync(CancellationToken cancel)
    {
        report("downloading borders");
        await using (var download = await http.GetStreamAsync(Url, cancel))
        await using (var file = File.Create(downloadPath))
        {
            await SteadyDownload.CopyAsync(download, file, cancel);
        }

        var countryNumbers = await CountryNumbersAsync(cancel);
        using var landscapesFile = await DownloadJsonAsync(LandscapesUrl, cancel);
        var landscapes = Landscape.In(landscapesFile.RootElement);
        var abolished = await AbolishedAmongAsync(RegionNumbersIn(downloadPath), cancel);
        report("converting borders");
        var temp = outputPath + ".new";
        var count = Convert(downloadPath, temp, countryNumbers, abolished, landscapes);
        CheckedReplacement.Replace(temp, outputPath, DataCounts.OfBorders, report);
        File.Delete(downloadPath);
        report($"done: {count:N0} regions and {landscapes.Count:N0} landscapes");
    }

    private async Task<JsonDocument> DownloadJsonAsync(string url, CancellationToken cancel)
    {
        await using var download = await http.GetStreamAsync(url, cancel);
        return await JsonDocument.ParseAsync(download, cancellationToken: cancel);
    }

    /// <summary>The Wikidata number of each country, by Natural Earth's own code for it.</summary>
    private async Task<IReadOnlyDictionary<string, string>> CountryNumbersAsync(CancellationToken cancel)
    {
        using var document = await DownloadJsonAsync(CountriesUrl, cancel);
        return document.RootElement.GetProperty("features").EnumerateArray()
            .Select(country => country.GetProperty("properties"))
            .Where(country => WikidataNumberOf(country, "WIKIDATAID") is not null)
            .ToDictionary(country => country.GetProperty("ADM0_A3").GetString()!, country => WikidataNumberOf(country, "WIKIDATAID")!);
    }

    private static IReadOnlyList<string> RegionNumbersIn(string geoJsonPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(geoJsonPath));
        return [.. document.RootElement.GetProperty("features").EnumerateArray()
            .Select(region => region.TryGetProperty("properties", out var properties) ? WikidataNumberOf(properties, "wikidataid") : null)
            .OfType<string>().Distinct()];
    }

    /// <summary>
    /// The regions that Wikidata has an end date for (P576): Natural Earth still draws provinces that were abolished years ago. Without
    /// an answer the build stops, so the guide never tells about them as if they were still there.
    /// </summary>
    private async Task<IReadOnlySet<string>> AbolishedAmongAsync(IReadOnlyList<string> numbers, CancellationToken cancel)
    {
        report("asking Wikidata which regions are abolished");
        var abolished = new HashSet<string>();
        foreach (var batch in numbers.Chunk(WikidataClient.BatchSize))
        {
            var rows = await wikidata.AskAsync(
                "SELECT DISTINCT ?region WHERE { VALUES ?region { " + WikidataClient.Values(batch) + " } ?region wdt:P576 ?end . FILTER(?end <= NOW()) }", cancel);
            if (rows is null)
            {
                throw new InvalidOperationException("Wikidata did not say which regions are abolished. Nothing was replaced; try again later.");
            }

            abolished.UnionWith(rows.Select(row => WikidataClient.NumberOf(row.GetValueOrDefault("region"))));
            await wikidata.RestAsync(cancel);
        }

        return abolished;
    }

    /// <summary>Writes the regions file from a GeoJSON file, and says how many regions it has. Nothing is written when there are none.</summary>
    public static int Convert(
        string geoJsonPath, string outputPath, IReadOnlyDictionary<string, string> countryNumbers, IReadOnlySet<string> abolished,
        IReadOnlyList<Landscape> landscapes)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(geoJsonPath));
        var count = 0;
        using (var output = File.Create(outputPath))
        using (var writer = new Utf8JsonWriter(output))
        {
            writer.WriteStartArray();
            foreach (var feature in document.RootElement.GetProperty("features").EnumerateArray())
            {
                count += WriteRegion(writer, feature, countryNumbers, abolished) ? 1 : 0;
            }

            foreach (var landscape in landscapes)
            {
                WriteLandscape(writer, landscape);
            }

            writer.WriteEndArray();
        }

        if (count == 0)
        {
            File.Delete(outputPath);
            throw new InvalidOperationException("The borders file has no regions: the format may have changed. Nothing was replaced.");
        }

        return count;
    }

    private static bool WriteRegion(
        Utf8JsonWriter writer, JsonElement feature, IReadOnlyDictionary<string, string> countryNumbers, IReadOnlySet<string> abolished)
    {
        if (GeoJsonOutline.Of(feature) is not { } outline)
        {
            return false;
        }

        var info = feature.TryGetProperty("properties", out var properties) ? properties : default;
        writer.WriteStartObject();
        writer.WriteString("country", TextOf(info, "admin"));
        writer.WriteString("region", TextOf(info, "name_en") ?? TextOf(info, "name"));
        writer.WriteString("regionType", (TextOf(info, "type_en") ?? "region").ToLowerInvariant());
        var number = WikidataNumberOf(info, "wikidataid");
        writer.WriteString("wikidata", number);
        writer.WriteBoolean("isAbolished", number is not null && abolished.Contains(number));
        writer.WriteString("countryWikidata", countryNumbers.GetValueOrDefault(TextOf(info, "adm0_a3") ?? ""));
        outline.WriteTo(writer);
        writer.WriteEndObject();
        return true;
    }

    private static void WriteLandscape(Utf8JsonWriter writer, Landscape landscape)
    {
        writer.WriteStartObject();
        writer.WriteBoolean("isLandscape", true);
        writer.WriteString("wikidata", landscape.Wikidata);
        landscape.Outline.WriteTo(writer);
        writer.WriteEndObject();
    }

    private static string? WikidataNumberOf(JsonElement properties, string name) =>
        TextOf(properties, name) is { } number && WikidataClient.IsNumber(number) ? number : null;

    private static string? TextOf(JsonElement properties, string name) =>
        properties.ValueKind == JsonValueKind.Object && properties.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
