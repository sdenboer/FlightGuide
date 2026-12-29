namespace FlightGuide.Builds.Map;

/// <summary>A place whose outline is made of several ways (a relation): a big lake, an airport, an island, a national park.</summary>
/// <param name="Ways">The ids of the ways around it, in any order.</param>
internal sealed record MapArea(long Id, MapTags Tags, long[] Ways);

/// <summary>The areas of the map, and the ways they are made of. The ways come in one by one; then each area gets its outline.</summary>
internal sealed class MapAreas
{
    private readonly HashSet<long> ways;
    private readonly Dictionary<long, long[]> nodesOfWay = [];

    public MapAreas(IReadOnlyList<MapArea> areas)
    {
        All = areas;
        ways = [.. areas.SelectMany(area => area.Ways)];
    }

    public IReadOnlyList<MapArea> All { get; }

    /// <summary>Every way that is a part of an area.</summary>
    public IReadOnlySet<long> Ways => ways;

    public void Remember(MapWay way)
    {
        if (ways.Contains(way.Id))
        {
            nodesOfWay[way.Id] = way.Nodes;
        }
    }

    /// <summary>
    /// The closed outlines of an area, as node ids. A way starts at the node where another one ends, in either direction. What does not
    /// close is left out: in an extract of the map some ways are missing.
    /// </summary>
    public List<long[]> Outlines(MapArea area)
    {
        var parts = area.Ways.Distinct().Where(nodesOfWay.ContainsKey).Select(way => nodesOfWay[way]).ToList();
        var partsAt = parts
            .SelectMany(part => new[] { (Node: part[0], Part: part), (Node: part[^1], Part: part) })
            .ToLookup(end => end.Node, end => end.Part);
        var used = new HashSet<long[]>();
        var outlines = new List<long[]>();
        foreach (var part in parts.Where(used.Add))
        {
            var outline = new List<long>(part);
            while (outline[0] != outline[^1] && partsAt[outline[^1]].FirstOrDefault(next => !used.Contains(next)) is { } next)
            {
                used.Add(next);
                outline.AddRange(next[0] == outline[^1] ? next.Skip(1) : next.Reverse().Skip(1));
            }

            if (outline[0] == outline[^1])
            {
                outlines.Add([.. outline]);
            }
        }

        return outlines;
    }
}
