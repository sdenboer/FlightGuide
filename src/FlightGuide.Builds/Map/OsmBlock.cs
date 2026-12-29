using System.Runtime.InteropServices;
using System.Text;

namespace FlightGuide.Builds.Map;

/// <summary>
/// One unpacked data block: its strings (every tag key and value of the block is a number pointing into them) and its groups
/// of nodes, ways and relations. Not shared between threads.
/// </summary>
internal sealed class OsmBlock
{
    private readonly byte[] data;
    private readonly List<(int Start, int Length)> strings = [];
    private readonly List<(int Start, int Length)> groups = [];
    private readonly string?[] texts;
    private readonly long latOffset;
    private readonly long lonOffset;
    private readonly long granularity = 100;

    private OsmBlock(byte[] data)
    {
        this.data = data;
        var reader = new ProtoReader(data);
        while (reader.More)
        {
            var (field, wireType) = reader.Next();
            switch (field)
            {
                case 1:
                    ReadStrings(reader.BytesRange());
                    break;
                case 2:
                    groups.Add(reader.BytesRange());
                    break;
                case 17:
                    granularity = reader.ReadInt32();
                    break;
                case 19:
                    latOffset = reader.ReadInt64();
                    break;
                case 20:
                    lonOffset = reader.ReadInt64();
                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        texts = new string?[strings.Count];
    }

    /// <summary>True when the block holds ways but no nodes: in a sorted file every node has been seen by then.</summary>
    public bool OnlyWaysAndRelations { get; private set; }

    public static OsmBlock Parse(byte[] data) => new(data);

    /// <summary>A string of the block, by its number. Each one is made only once, when it is first asked for.</summary>
    public string Text(int index) =>
        texts[index] ??= Encoding.UTF8.GetString(data, strings[index].Start, strings[index].Length);

    /// <summary>Hands every node, way and relation of the block to <paramref name="entities"/>.</summary>
    public void Read(IOsmEntities entities)
    {
        var keys = new List<int>();
        var values = new List<int>();
        var nodes = new List<long>();
        var members = new List<OsmMember>();
        var sawNodes = false;
        var sawWays = false;
        foreach (var (start, length) in groups)
        {
            var group = new ProtoReader(data.AsSpan(start, length));
            while (group.More)
            {
                var (field, wireType) = group.Next();
                if (wireType != ProtoReader.LengthDelimited)
                {
                    group.Skip(wireType);
                    continue;
                }

                var (inGroup, size) = group.BytesRange();
                var range = (start + inGroup, size);            // where it is in the whole block
                switch (field)
                {
                    case 1:
                        sawNodes = true;
                        if (entities.WantsNodes)
                        {
                            ReadNode(range, entities, keys, values);
                        }

                        break;
                    case 2:
                        sawNodes = true;
                        if (entities.WantsNodes)
                        {
                            ReadDenseNodes(range, entities, keys, values);
                        }

                        break;
                    case 3:
                        sawWays = true;
                        if (entities.WantsWays)
                        {
                            ReadWay(range, entities, keys, values, nodes);
                        }

                        break;
                    case 4:
                        if (entities.WantsRelations)
                        {
                            ReadRelation(range, entities, keys, values, members);
                        }

                        break;
                    default:
                        break;                                  // changesets
                }
            }
        }

        OnlyWaysAndRelations = !sawNodes && (sawWays || groups.Count > 0);
    }

    private void ReadStrings((int Start, int Length) range)
    {
        var reader = new ProtoReader(data.AsSpan(range.Start, range.Length));
        while (reader.More)
        {
            var (field, wireType) = reader.Next();
            if (field == 1 && wireType == ProtoReader.LengthDelimited)
            {
                var (start, length) = reader.BytesRange();
                strings.Add((range.Start + start, length));
            }
            else
            {
                reader.Skip(wireType);
            }
        }
    }

    private int Lat(long value) => (int)Math.Round((latOffset + (granularity * value)) / 100.0);

    private int Lon(long value) => (int)Math.Round((lonOffset + (granularity * value)) / 100.0);

    private void ReadNode((int Start, int Length) range, IOsmEntities entities, List<int> keys, List<int> values)
    {
        keys.Clear();
        values.Clear();
        long id = 0, lat = 0, lon = 0;
        var reader = new ProtoReader(data.AsSpan(range.Start, range.Length));
        while (reader.More)
        {
            var (field, wireType) = reader.Next();
            switch (field)
            {
                case 1:
                    id = reader.ReadSigned();
                    break;
                case 2:
                    ReadNumbers(reader.ReadBytes(), keys);
                    break;
                case 3:
                    ReadNumbers(reader.ReadBytes(), values);
                    break;
                case 8:
                    lat = reader.ReadSigned();
                    break;
                case 9:
                    lon = reader.ReadSigned();
                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        entities.Node(this, id, Lat(lat), Lon(lon), CollectionsMarshal.AsSpan(keys), CollectionsMarshal.AsSpan(values));
    }

    private void ReadDenseNodes((int Start, int Length) range, IOsmEntities entities, List<int> keys, List<int> values)
    {
        ReadOnlySpan<byte> ids = default, lats = default, lons = default, tags = default;
        var reader = new ProtoReader(data.AsSpan(range.Start, range.Length));
        while (reader.More)
        {
            var (field, wireType) = reader.Next();
            switch (field)
            {
                case 1:
                    ids = reader.ReadBytes();
                    break;
                case 8:
                    lats = reader.ReadBytes();
                    break;
                case 9:
                    lons = reader.ReadBytes();
                    break;
                case 10:
                    tags = reader.ReadBytes();
                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        var idReader = new ProtoReader(ids);
        var latReader = new ProtoReader(lats);
        var lonReader = new ProtoReader(lons);
        var tagReader = new ProtoReader(tags);
        long id = 0, lat = 0, lon = 0;
        while (idReader.More)
        {
            id += idReader.ReadSigned();
            lat += latReader.ReadSigned();
            lon += lonReader.ReadSigned();
            keys.Clear();
            values.Clear();
            while (tagReader.More)
            {
                var key = tagReader.ReadInt32();
                if (key == 0)
                {
                    break;
                }

                keys.Add(key);
                values.Add(tagReader.ReadInt32());
            }

            entities.Node(this, id, Lat(lat), Lon(lon), CollectionsMarshal.AsSpan(keys), CollectionsMarshal.AsSpan(values));
        }
    }

    private void ReadWay((int Start, int Length) range, IOsmEntities entities, List<int> keys, List<int> values, List<long> nodes)
    {
        keys.Clear();
        values.Clear();
        nodes.Clear();
        long id = 0;
        var reader = new ProtoReader(data.AsSpan(range.Start, range.Length));
        while (reader.More)
        {
            var (field, wireType) = reader.Next();
            switch (field)
            {
                case 1:
                    id = reader.ReadInt64();
                    break;
                case 2:
                    ReadNumbers(reader.ReadBytes(), keys);
                    break;
                case 3:
                    ReadNumbers(reader.ReadBytes(), values);
                    break;
                case 8:
                    var refs = new ProtoReader(reader.ReadBytes());
                    long node = 0;
                    while (refs.More)
                    {
                        node += refs.ReadSigned();
                        nodes.Add(node);
                    }

                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        entities.Way(this, id, CollectionsMarshal.AsSpan(keys), CollectionsMarshal.AsSpan(values), CollectionsMarshal.AsSpan(nodes));
    }

    private void ReadRelation((int Start, int Length) range, IOsmEntities entities, List<int> keys, List<int> values, List<OsmMember> members)
    {
        keys.Clear();
        values.Clear();
        members.Clear();
        long id = 0;
        ReadOnlySpan<byte> roles = default, ids = default, kinds = default;
        var reader = new ProtoReader(data.AsSpan(range.Start, range.Length));
        while (reader.More)
        {
            var (field, wireType) = reader.Next();
            switch (field)
            {
                case 1:
                    id = reader.ReadInt64();
                    break;
                case 2:
                    ReadNumbers(reader.ReadBytes(), keys);
                    break;
                case 3:
                    ReadNumbers(reader.ReadBytes(), values);
                    break;
                case 8:
                    roles = reader.ReadBytes();
                    break;
                case 9:
                    ids = reader.ReadBytes();
                    break;
                case 10:
                    kinds = reader.ReadBytes();
                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        var roleReader = new ProtoReader(roles);
        var idReader = new ProtoReader(ids);
        var kindReader = new ProtoReader(kinds);
        long member = 0;
        while (idReader.More)
        {
            member += idReader.ReadSigned();
            members.Add(new OsmMember(member, (OsmMemberKind)kindReader.ReadInt32(), Text(roleReader.ReadInt32())));
        }

        entities.Relation(this, id, CollectionsMarshal.AsSpan(keys), CollectionsMarshal.AsSpan(values), CollectionsMarshal.AsSpan(members));
    }

    private static void ReadNumbers(ReadOnlySpan<byte> packed, List<int> into)
    {
        var reader = new ProtoReader(packed);
        while (reader.More)
        {
            into.Add(reader.ReadInt32());
        }
    }
}
