using System.Text.Json;
using FlightGuide.Core.Domain.Filters;

namespace FlightGuide.Builds.Map;

/// <summary>What a map place is, from its OpenStreetMap tags: its filter, its type ("natural peak"), its name and the few extras kept.</summary>
internal sealed record MapTags(string Filter, string Type, string Name, string? Extra, string? Wikidata, string? Wikipedia);

/// <summary>
/// Which OpenStreetMap objects become map places: an object needs a tag of a
/// map filter (the first such tag in the object's own order decides the filter) and a name, or a "ref" for roads. Kept besides:
/// elevation, ICAO code, whether it has a Wikipedia article, and now also its Wikidata number and wikipedia tag themselves.
/// </summary>
internal sealed class MapTagMatcher
{
    private readonly Dictionary<string, Dictionary<string, string>> filterByKeyAndValue = [];

    public MapTagMatcher(IReadOnlyList<MapFilter> filters)
    {
        foreach (var filter in filters)
        {
            foreach (var tag in filter.Tags)
            {
                if (!filterByKeyAndValue.TryGetValue(tag.Key, out var byValue))
                {
                    filterByKeyAndValue[tag.Key] = byValue = [];
                }

                byValue[tag.Value] = filter.Id;
            }
        }
    }

    public MapTags? Match(OsmBlock block, ReadOnlySpan<int> keys, ReadOnlySpan<int> values)
    {
        string? filter = null, type = null, name = null, englishName = null, reference = null;
        string? elevation = null, icao = null, wikipedia = null, wikidata = null;
        var named = false;
        for (var i = 0; i < keys.Length && i < values.Length; i++)
        {
            var key = block.Text(keys[i]);
            switch (key)
            {
                case "name":
                    named = true;
                    name = block.Text(values[i]);
                    break;
                case "name:en":
                    englishName = block.Text(values[i]);
                    break;
                case "ref":
                    named = true;
                    reference = block.Text(values[i]);
                    break;
                case "ele":
                    elevation = block.Text(values[i]);
                    break;
                case "icao":
                    icao = block.Text(values[i]);
                    break;
                case "wikipedia":
                    wikipedia = block.Text(values[i]);
                    break;
                case "wikidata":
                    wikidata = block.Text(values[i]);
                    break;
                default:
                    break;
            }

            if (filter is null && filterByKeyAndValue.TryGetValue(key, out var byValue))
            {
                var value = block.Text(values[i]);
                if (byValue.TryGetValue(value, out var id))
                {
                    filter = id;
                    type = $"{key} {value}".Replace('_', ' ');
                }
            }
        }

        if (filter is null || !named)
        {
            return null;
        }

        var shown = !string.IsNullOrEmpty(englishName) ? englishName
            : !string.IsNullOrEmpty(name) ? name
            : filter == "roads" ? reference : null;              // motorways are known by their number
        return string.IsNullOrEmpty(shown)
            ? null
            : new MapTags(filter, type!, shown, Extra(elevation, icao, wikipedia, wikidata), NullIfEmpty(wikidata), NullIfEmpty(wikipedia));
    }

    private static string? NullIfEmpty(string? text) => string.IsNullOrEmpty(text) ? null : text;

    private static string? Extra(string? elevation, string? icao, string? wikipedia, string? wikidata)
    {
        var extra = new Dictionary<string, object>();
        if (!string.IsNullOrEmpty(elevation))
        {
            extra["ele"] = elevation;
        }

        if (!string.IsNullOrEmpty(icao))
        {
            extra["icao"] = icao;
        }

        if (!string.IsNullOrEmpty(wikipedia) || !string.IsNullOrEmpty(wikidata))
        {
            extra["wiki"] = 1;
        }

        return extra.Count > 0 ? JsonSerializer.Serialize(extra) : null;
    }
}
