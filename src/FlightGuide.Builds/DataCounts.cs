using System.Text.Json;

namespace FlightGuide.Builds;

/// <summary>How much of everything is in a data file, by what it is: "castles", "regions".</summary>
internal static class DataCounts
{
    /// <summary>The places of each filter the map was built with, also of a filter that found nothing.</summary>
    public static IReadOnlyDictionary<string, long> OfMap(string path)
    {
        using var db = Database.OpenToRead(path);
        var info = db.ReadInfo();
        var found = JsonSerializer.Deserialize<Dictionary<string, long>>(info["counts"])!;
        var filters = JsonSerializer.Deserialize<List<string>>(info["dishes"])!;
        return filters.ToDictionary(filter => filter, filter => found.GetValueOrDefault(filter));
    }

    public static IReadOnlyDictionary<string, long> OfWikipedia(string path)
    {
        using var db = Database.OpenToRead(path);
        var counts = new Dictionary<string, long>
        {
            ["articles"] = Count("articles"),
            ["types"] = Count("types"),
            ["Atlas Obscura places"] = Count("atlas_obscura"),
        };
        if (db.ColumnsOf("articles").Contains("score"))
        {
            counts["places with a fame score"] = Count("articles WHERE score IS NOT NULL");
        }

        return counts;

        long Count(string rows) => db.Query($"SELECT COUNT(*) FROM {rows}", row => row.GetInt64(0)).Single();
    }

    public static IReadOnlyDictionary<string, long> OfBorders(string path)
    {
        using var file = File.OpenRead(path);
        using var borders = JsonDocument.Parse(file);
        var landscapes = borders.RootElement.EnumerateArray().LongCount(border => border.TryGetProperty("isLandscape", out _));
        return new Dictionary<string, long>
        {
            ["regions"] = borders.RootElement.GetArrayLength() - landscapes,
            ["landscapes"] = landscapes,
        };
    }
}
