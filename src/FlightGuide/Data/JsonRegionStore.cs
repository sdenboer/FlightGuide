using System.Text.Json;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Data;

/// <summary>
/// Country, province or state and landscapes from the regions file: Natural Earth's outlines as JSON. When the file is rebuilt (or first
/// built) while FlightGuide runs, the new one is read at the next lookup.
/// </summary>
internal sealed class JsonRegionStore(string path) : IRegionStore
{
    private readonly Lock gate = new();
    private (DateTime WrittenUtc, BorderMap Map)? loaded;

    public Locality WhereIs(double latitude, double longitude) => Current().WhereIs(latitude, longitude);

    public IReadOnlyList<string> LandscapesAt(double latitude, double longitude) => Current().LandscapesAt(latitude, longitude);

    private BorderMap Current()
    {
        var written = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
        lock (gate)
        {
            if (loaded is not { } known || known.WrittenUtc != written)
            {
                loaded = (written, Load(path));
            }

            return loaded.Value.Map;
        }
    }

    private static BorderMap Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new DataNotBuiltException("not downloaded yet");
        }

        using var stream = File.OpenRead(path);
        var file = JsonSerializer.Deserialize<List<AreaInFile>>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var landscapes = file.Where(area => area.IsLandscape).Select(area => new LandscapeOutline(OutlineOf(area), area.Wikidata!)).ToList();
        var regions = file.Where(area => !area.IsLandscape).Select(area => new BorderOutline(OutlineOf(area), LocalityOf(area))).ToList();
        return new BorderMap(regions, landscapes);
    }

    private static AreaOutline OutlineOf(AreaInFile area) => new(area.MinLat, area.MinLon, area.MaxLat, area.MaxLon, area.Polygons);

    private static Locality LocalityOf(AreaInFile area) =>
        new(area.Country, area.Region, area.RegionType, area.Wikidata, area.CountryWikidata, area.IsAbolished);

    /// <param name="IsLandscape">Not there in a file from before the landscapes.</param>
    private sealed record AreaInFile(
        double MinLat, double MinLon, double MaxLat, double MaxLon,
        string? Country, string? Region, string? RegionType, string? Wikidata, string? CountryWikidata, bool IsAbolished, bool IsLandscape,
        List<List<List<double>>> Polygons);
}
