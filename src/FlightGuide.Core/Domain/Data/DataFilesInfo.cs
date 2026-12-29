namespace FlightGuide.Core.Domain.Data;

/// <summary>The version of a data file, as you see it: the day it was built.</summary>
public static class DataVersion
{
    /// <param name="built">As the data file has it: "2026-12-28 15:35".</param>
    public static string Of(string built) => built.Split(' ')[0];
}

/// <summary>Null for what is not downloaded yet.</summary>
public sealed record DataFilesInfo(
    MapInfo Map,
    WikipediaInfo Wikipedia,
    BordersInfo Borders,
    DataSizes Sizes);

/// <summary>The date the map was built, and the filters it was built with.</summary>
public sealed record MapInfo(string? Built, IReadOnlyList<string> Filters, long Places);

public sealed record WikipediaInfo(string? Built, string? Articles, IReadOnlyList<string> Languages);

public sealed record BordersInfo(bool There, int Regions, string? Built);

public sealed record DataSizes(long Map, long Wikipedia, long Borders);
