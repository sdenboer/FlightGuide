using FlightGuide.Builds.Fame;
using FlightGuide.Builds.Map;
using FlightGuide.Builds.Wikipedia;
using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Builds;

/// <summary>Builds the map, Wikipedia and borders files in data\, and does the two smaller updates of the Wikipedia file.</summary>
internal sealed class DataBuilder(AppFolders folders, IReadOnlyList<MapFilter> mapFilters, FameRules fame)
{
    /// <summary>English comes first, because the guide talks English: a place gets its title from the first of these that has it.</summary>
    private static readonly string[] wikipediaLanguages = ["en", "de", "nl"];

    private string Planet => Path.Combine(folders.Downloads, "planet-latest.osm.pbf");

    public void BuildWikipedia(Action<string> report)
    {
        using var http = StartDownloads();
        Finish(Wikipedia(http, report).RunAsync(CancellationToken.None));
    }

    public void BuildBorders(Action<string> report)
    {
        using var http = StartDownloads();
        var borders = new BordersBuild(
            http, new WikidataClient(http, report: report), folders.Writable(folders.Data, "regions.geojson"), folders.Writable(folders.Borders), report);
        Finish(borders.RunAsync(CancellationToken.None));
        File.WriteAllText(folders.Writable(folders.BordersBuilt), Database.NowText());
    }

    /// <summary>The world map file the map is built from.</summary>
    public void DownloadPlanet(Action<string> report)
    {
        using var http = StartDownloads();
        Finish(new PlanetDownload(http, folders.Writable(Planet), report).RunAsync(CancellationToken.None));
    }

    /// <summary>Builds from an extract of the world map into map-(its name).sqlite, to compare with. It leaves map.sqlite alone.</summary>
    public void BuildMapFromExtract(string extract, Action<string> report)
    {
        var name = Path.GetFileName(extract).Replace(".osm.pbf", "", StringComparison.OrdinalIgnoreCase);
        BuildMap(extract, folders.Writable(folders.Data, $"map-{name}.sqlite"), report);
    }

    /// <summary>Only puts in which places are on Atlas Obscura.</summary>
    public void UpdateAtlasObscura(Action<string> report)
    {
        using var http = BuildHttp.Create();
        var query = new AtlasObscuraQuery(new WikidataClient(http, report: report), report);
        Finish(new AtlasObscuraUpdate(query, folders.Writable(folders.Wikipedia), report).RunAsync(CancellationToken.None));
        MarkWikipediaAsBuiltNow();
    }

    /// <summary>Only works out how famous each article is.</summary>
    public void UpdateFame(Action<string> report)
    {
        using var http = BuildHttp.Create();
        Finish(Fame(http, report).RunAsync(CancellationToken.None));
        MarkWikipediaAsBuiltNow();
    }

    /// <summary>Otherwise nobody sees that the file is a newer one: not the packing for GitHub, and not the FlightGuide of a user.</summary>
    private void MarkWikipediaAsBuiltNow()
    {
        using var db = Database.OpenToChange(folders.Writable(folders.Wikipedia));
        db.SaveInfo("built", Database.NowText());
    }

    private WikipediaBuild Wikipedia(HttpClient http, Action<string> report)
    {
        var wikidata = new WikidataClient(http, report: report);
        return new WikipediaBuild(
            new DumpDownloads(http, folders.Writable(folders.Downloads), report), new EventFacts(wikidata, report), new AtlasObscuraQuery(wikidata, report),
            folders.Writable(folders.Wikipedia), wikipediaLanguages, report, Fame(http, report).AddToAsync);
    }

    private FameUpdate Fame(HttpClient http, Action<string> report)
    {
        var factsPath = folders.Writable(folders.Downloads, "wikidata-facts.sqlite");
        WikidataFactsFile.StartFrom(WikidataFactsFile.Shipped(), factsPath);
        return new FameUpdate(
            new PageViews(http, folders.Writable(folders.Downloads), report),
            new WikidataFactsFile(new WikidataClient(http, report: report), factsPath, fame.WorldHeritage, report),
            fame, folders.Writable(folders.Wikipedia), Path.Combine(folders.Root, "src", "FlightGuide.Builds", "Fame", "fame-check.csv"), report);
    }

    public void BuildMap(Action<string> report)
    {
        if (!File.Exists(Planet))
        {
            throw new FileNotFoundException("There is no world map file yet: download it first (planet).");
        }

        BuildMap(Planet, folders.Writable(folders.Map), report);
    }

    private void BuildMap(string source, string output, Action<string> report) =>
        new MapBuild(mapFilters, source, output, folders.Writable(folders.Data, "map_build"), report).Run();

    private HttpClient StartDownloads()
    {
        Directory.CreateDirectory(folders.Writable(folders.Downloads));
        return BuildHttp.Create();
    }

    private static void Finish(Task build) => build.GetAwaiter().GetResult();
}
