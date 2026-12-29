using System.Text;

namespace FlightGuide.Builds.Map;

/// <summary>Step 1 for one block: its matching areas, places whose outline is made of several ways.</summary>
internal sealed class FindAreas(MapTagMatcher matcher) : IOsmEntities
{
    private const string TypeKey = "type";
    private const string InnerRole = "inner";

    /// <summary>The types of relation that are an area. Others are routes, rivers and streets: their ways are in the map already.</summary>
    private static readonly HashSet<string> AreaTypes = ["multipolygon", "boundary"];

    /// <summary>A town is a point at its centre in the map; its municipal border would be a second one, with its first corner as the town.</summary>
    private static readonly HashSet<string> TypesWithAPointOfTheirOwn =
    [
        "place city", "place town", "place village", "place hamlet", "place suburb", "place quarter", "place neighbourhood", "place locality", "place farm",
    ];

    public List<MapArea> Areas { get; } = [];

    public bool WantsNodes => false;

    public bool WantsWays => false;

    public bool WantsRelations => true;

    public void Node(OsmBlock block, long id, int lat, int lon, ReadOnlySpan<int> keys, ReadOnlySpan<int> values)
    {
    }

    public void Way(OsmBlock block, long id, ReadOnlySpan<int> keys, ReadOnlySpan<int> values, ReadOnlySpan<long> nodes)
    {
    }

    public void Relation(OsmBlock block, long id, ReadOnlySpan<int> keys, ReadOnlySpan<int> values, ReadOnlySpan<OsmMember> members)
    {
        if (!IsArea(block, keys, values) || matcher.Match(block, keys, values) is not { } tags || TypesWithAPointOfTheirOwn.Contains(tags.Type))
        {
            return;
        }

        var ways = new List<long>();
        foreach (var member in members)
        {
            if (member.Kind == OsmMemberKind.Way && member.Role != InnerRole)
            {
                ways.Add(member.Id);
            }
        }

        if (ways.Count > 0)
        {
            Areas.Add(new MapArea(id, tags, [.. ways]));
        }
    }

    private static bool IsArea(OsmBlock block, ReadOnlySpan<int> keys, ReadOnlySpan<int> values)
    {
        for (var i = 0; i < keys.Length && i < values.Length; i++)
        {
            if (block.Text(keys[i]) == TypeKey)
            {
                return AreaTypes.Contains(block.Text(values[i]));
            }
        }

        return false;
    }
}

/// <summary>
/// Step 2 for one block: its matching named points, and its matching ways and those of the areas (put aside, with their nodes marked as
/// needed).
/// </summary>
internal sealed class FindPlaces(MapTagMatcher matcher, IReadOnlySet<long> waysOfAreas, NodeLocations needed) : IOsmEntities
{
    private const int LeastNodesOfAWay = 2;

    private readonly MemoryStream ways = new();
    private BinaryWriter? writer;

    public List<(string Id, MapTags Tags, IReadOnlyList<(int Lat, int Lon)> Points)> Points { get; } = [];

    public long WayCount { get; private set; }

    public bool WantsNodes => true;

    public bool WantsWays => true;

    public bool WantsRelations => false;

    public void Node(OsmBlock block, long id, int lat, int lon, ReadOnlySpan<int> keys, ReadOnlySpan<int> values)
    {
        if (keys.Length > 0 && matcher.Match(block, keys, values) is { } tags)
        {
            Points.Add(($"osm:node:{id}", tags, new[] { (lat, lon) }));
        }
    }

    public void Way(OsmBlock block, long id, ReadOnlySpan<int> keys, ReadOnlySpan<int> values, ReadOnlySpan<long> nodes)
    {
        if (nodes.Length < LeastNodesOfAWay)
        {
            return;
        }

        var tags = matcher.Match(block, keys, values);
        if (tags is null && !waysOfAreas.Contains(id))
        {
            return;
        }

        writer ??= new BinaryWriter(ways, Encoding.UTF8, leaveOpen: true);
        WaysFile.Write(writer, id, tags, nodes);
        foreach (var node in nodes)
        {
            needed.Need(node);
        }

        WayCount++;
    }

    public void Relation(OsmBlock block, long id, ReadOnlySpan<int> keys, ReadOnlySpan<int> values, ReadOnlySpan<OsmMember> members)
    {
    }

    public void CopyWaysTo(Stream file)
    {
        writer?.Flush();
        ways.Position = 0;
        ways.CopyTo(file);
    }
}

/// <summary>Step 3 for one block: the locations of the nodes the ways need.</summary>
internal sealed class LocateNodes(NodeLocations needed) : IOsmEntities
{
    public bool WantsNodes => true;

    public bool WantsWays => false;

    public bool WantsRelations => false;

    public void Node(OsmBlock block, long id, int lat, int lon, ReadOnlySpan<int> keys, ReadOnlySpan<int> values) => needed.Found(id, lat, lon);

    public void Way(OsmBlock block, long id, ReadOnlySpan<int> keys, ReadOnlySpan<int> values, ReadOnlySpan<long> nodes)
    {
    }

    public void Relation(OsmBlock block, long id, ReadOnlySpan<int> keys, ReadOnlySpan<int> values, ReadOnlySpan<OsmMember> members)
    {
    }
}
