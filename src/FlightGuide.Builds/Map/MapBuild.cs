using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using FlightGuide.Core.Domain.Filters;
using Microsoft.Data.Sqlite;

namespace FlightGuide.Builds.Map;

/// <summary>
/// Builds map.sqlite from an OpenStreetMap .osm.pbf file (the whole world, or an extract). Four steps:
///   1. every relation: the areas that match a filter are kept (big lakes, airports and parks are made of several ways);
///   2. every node and way: named points that match a filter are saved; matching ways and those of the areas are put aside, and their nodes marked;
///   3. the nodes again (in a sorted file it stops where the ways start): the locations of the marked ones are kept;
///   4. the ways put aside get their points, without the ones that hardly matter (<see cref="OutlineThinner"/>), and are saved; then the areas, each with its largest outline.
/// The new file only replaces the old one when it is complete, and not when a lot is missing from it.
/// </summary>
internal sealed class MapBuild(IReadOnlyList<MapFilter> filters, string source, string outputPath, string workFolder, Action<string> report)
{
    private const int LeastPointsOfALine = 2;
    private const int CacheKilobytes = 1_000_000;

    private readonly MapTagMatcher matcher = new(filters);
    private readonly NodeLocations needed = new();
    private MapAreas areas = new([]);
    private readonly Dictionary<string, int> counts = [];
    private readonly List<string> timings = [];
    private readonly Lock gate = new();
    private readonly string waysPath = Path.Combine(workFolder, "ways.bin");
    private readonly string newMapPath = Path.Combine(workFolder, "map.sqlite");

    private int PlacesSaved => counts.Values.Sum();

    public void Run()
    {
        if (!File.Exists(source))
        {
            throw new FileNotFoundException($"There is no map file at {source}.");
        }

        var started = DateTime.UtcNow;
        Directory.CreateDirectory(workFolder);
        try
        {
            using (var db = Database.CreateNew(newMapPath))
            {
                db.Run($"PRAGMA cache_size = -{CacheKilobytes}");
                MapWriter.CreateTables(db);
                Build(db);
                SaveInfo(db);
            }

            CheckedReplacement.Replace(newMapPath, outputPath, DataCounts.OfMap, report);
        }
        finally
        {
            File.Delete(waysPath);
            File.Delete(newMapPath);
        }

        report($"done: {PlacesSaved:N0} places from {Path.GetFileName(source)} in {MinutesSince(started)} ({string.Join(", ", timings)})");
    }

    private void Build(SqliteConnection db)
    {
        var isSorted = false;
        long ways = 0;
        Timed("step 1", () => areas = FindAreas());
        report($"{areas.All.Count:N0} areas are made of {areas.Ways.Count:N0} lines");
        Timed("step 2", () => (isSorted, ways) = SavePoints(db));
        needed.Freeze();
        report($"{PlacesSaved:N0} points saved; {ways:N0} lines and outlines need {needed.Count:N0} nodes ({needed.Count * NodeLocations.BytesPerNode / 1e9:N1} GB)");
        Timed("step 3", () => LocateNodes(isSorted));
        Timed("step 4", () => SaveWaysAndAreas(db, ways));
    }

    /// <summary>Step 1.</summary>
    private MapAreas FindAreas()
    {
        var found = new List<MapArea>();
        ReadThrough("step 1 of 4: finding big places", stop: null, _ => { }, block =>
        {
            var inBlock = new FindAreas(matcher);
            block.Read(inBlock);
            lock (gate)
            {
                found.AddRange(inBlock.Areas);
            }
        });
        return new MapAreas([.. found.OrderBy(area => area.Id)]);
    }

    /// <summary>Step 2. Says whether the file is sorted (all its nodes first), and how many ways were put aside.</summary>
    private (bool IsSorted, long Ways) SavePoints(SqliteConnection db)
    {
        var isSorted = false;
        long ways = 0;
        using var waysFile = File.Create(waysPath, OsmPbf.FileBufferBytes);
        using var map = new MapWriter(db, counts);
        ReadThrough("step 2 of 4: picking places from the map", stop: null, header => isSorted = header, block =>
        {
            var found = new FindPlaces(matcher, areas.Ways, needed);
            block.Read(found);
            lock (gate)
            {
                foreach (var place in found.Points)
                {
                    map.Add(place.Id, place.Tags, place.Points);
                }

                found.CopyWaysTo(waysFile);
                ways += found.WayCount;
            }
        });
        map.Commit();
        return (isSorted, ways);
    }

    private void LocateNodes(bool isSorted)
    {
        var hasSeenAllNodes = false;
        ReadThrough("step 3 of 4: finding the points of the lines", () => hasSeenAllNodes, _ => { }, block =>
        {
            block.Read(new LocateNodes(needed));
            if (isSorted && block.OnlyWaysAndRelations)
            {
                hasSeenAllNodes = true;
            }
        });
    }

    private void SaveWaysAndAreas(SqliteConnection db, long ways)
    {
        var progress = new PercentReport(percent => report($"step 4 of 4: saving lines and outlines: {percent}%"));
        long done = 0;
        using var map = new MapWriter(db, counts);
        foreach (var way in WaysFile.Read(waysPath))
        {
            areas.Remember(way);
            if (way.Tags is { } tags && PointsOf(way.Nodes) is { Count: >= LeastPointsOfALine } points)
            {
                map.Add($"osm:way:{way.Id}", tags, OutlineThinner.Thin(points));
            }

            done++;
            progress.Update((double)done / ways);
        }

        SaveAreas(map);
        map.Commit();
    }

    /// <summary>A place has one outline in the map, so an area of several pieces (a group of islands) gets the largest.</summary>
    private void SaveAreas(MapWriter map)
    {
        foreach (var area in areas.All)
        {
            var outlines = areas.Outlines(area).Select(PointsOf).Where(points => points.Count >= LeastPointsOfALine).ToList();
            if (outlines.Count > 0)
            {
                map.Add($"osm:relation:{area.Id}", area.Tags, OutlineThinner.Thin(outlines.MaxBy(Size)!));
            }
        }
    }

    /// <summary>How big an outline is, on a flat map: enough to compare the pieces of one area.</summary>
    private static double Size(List<(int Lat, int Lon)> outline)
    {
        var twice = 0.0;
        for (var i = 1; i < outline.Count; i++)
        {
            var (from, to) = (outline[i - 1], outline[i]);
            twice += ((double)from.Lon * to.Lat) - ((double)to.Lon * from.Lat);
        }

        return Math.Abs(twice) / 2;
    }

    private List<(int Lat, int Lon)> PointsOf(long[] nodes)
    {
        var points = new List<(int Lat, int Lon)>(nodes.Length);
        foreach (var node in nodes)
        {
            if (needed.TryGet(node, out var lat, out var lon))
            {
                points.Add((lat, lon));
            }
        }

        return points;
    }

    /// <summary>Reads the whole map file once, every data block on whichever core is free.</summary>
    /// <param name="header">Gets whether the file is sorted.</param>
    private void ReadThrough(string label, Func<bool>? stop, Action<bool> header, Action<OsmBlock> each)
    {
        using var file = OsmPbf.OpenToReadThrough(source);
        var progress = new PercentReport(percent => report($"{label}: {percent}%"));
        var blobs = Partitioner.Create(OsmPbf.Blobs(file, progress.Update, stop), EnumerablePartitionerOptions.NoBuffering);
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) };
        try
        {
            Parallel.ForEach(blobs, options, blob =>
            {
                if (blob.Type == OsmPbf.HeaderBlob)
                {
                    header(OsmPbf.ReadHeader(OsmPbf.Unpack(blob)));
                }
                else if (blob.Type == OsmPbf.DataBlob)
                {
                    each(OsmBlock.Parse(OsmPbf.Unpack(blob)));
                }
            });
        }
        catch (AggregateException problem) when (problem.InnerExceptions.Count > 0)
        {
            ExceptionDispatchInfo.Capture(problem.InnerExceptions[0]).Throw();
        }
    }

    private void SaveInfo(SqliteConnection db)
    {
        db.SaveInfo("built", Database.NowText());
        db.SaveInfo("counts", JsonSerializer.Serialize(counts));
        db.SaveInfo("dishes", JsonSerializer.Serialize(filters.Select(filter => filter.Id).Order(StringComparer.Ordinal)));
        db.SaveInfo("source", Path.GetFileName(source));
        db.SaveInfo("builder", "FlightGuide .NET");
    }

    private void Timed(string step, Action run)
    {
        var started = DateTime.UtcNow;
        run();
        timings.Add($"{step} {MinutesSince(started)}");
    }

    private static string MinutesSince(DateTime since) => $"{(DateTime.UtcNow - since).TotalMinutes:N0} min";
}
