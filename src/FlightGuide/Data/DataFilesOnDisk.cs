using System.Text.Json;
using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Ports.Out;
using Microsoft.Data.Sqlite;

namespace FlightGuide.Data;

/// <summary>What there is of the map, Wikipedia and borders: the info tables of the databases, and the sizes of the files.</summary>
internal sealed class DataFilesOnDisk(string mapPath, string wikipediaPath, string bordersPath, string bordersBuiltPath) : IDataFiles
{
    private DateTime bordersCountedAtUtc = DateTime.MinValue;
    private int bordersCount;

    public DataFilesInfo Read()
    {
        var map = InfoOf(mapPath);
        var wikipedia = InfoOf(wikipediaPath);
        return new DataFilesInfo(
            new MapInfo(map.GetValueOrDefault("built"), List(map, "dishes"), CountPlaces(map)),
            new WikipediaInfo(wikipedia.GetValueOrDefault("built"), wikipedia.GetValueOrDefault("articles"), List(wikipedia, "languages")),
            new BordersInfo(SizeOf(bordersPath) > 0, CountBorders(), File.Exists(bordersBuiltPath) ? File.ReadAllText(bordersBuiltPath).Trim() : null),
            new DataSizes(SizeOf(mapPath), SizeOf(wikipediaPath), SizeOf(bordersPath)));
    }

    private static long SizeOf(string path) => File.Exists(path) ? new FileInfo(path).Length : 0;

    private static Dictionary<string, string> InfoOf(string path)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            using var db = Database.OpenToRead(path);
            return db.ReadInfo();
        }
        catch (SqliteException)
        {
            return [];
        }
    }

    private static List<string> List(Dictionary<string, string> info, string key) =>
        info.TryGetValue(key, out var json) ? JsonSerializer.Deserialize<List<string>>(json) ?? [] : [];

    /// <summary>The map keeps how many places each filter found.</summary>
    private static long CountPlaces(Dictionary<string, string> info) =>
        info.TryGetValue("counts", out var json) ? JsonSerializer.Deserialize<Dictionary<string, long>>(json)?.Values.Sum() ?? 0 : 0;

    /// <summary>The borders file is big: it is only read again when it changes.</summary>
    private int CountBorders()
    {
        if (!File.Exists(bordersPath))
        {
            return 0;
        }

        var changedAtUtc = File.GetLastWriteTimeUtc(bordersPath);
        if (changedAtUtc != bordersCountedAtUtc)
        {
            using var file = File.OpenRead(bordersPath);
            using var regions = JsonDocument.Parse(file);
            bordersCount = regions.RootElement.GetArrayLength();
            bordersCountedAtUtc = changedAtUtc;
        }

        return bordersCount;
    }
}
