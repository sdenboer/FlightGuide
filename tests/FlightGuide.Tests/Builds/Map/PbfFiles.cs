using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace FlightGuide.Tests.Builds.Map;

/// <summary>A made-up node for a test map file: tags as "key=value".</summary>
internal sealed record TestNode(long Id, double Lat, double Lon, params string[] Tags);

/// <summary>A made-up way for a test map file.</summary>
internal sealed record TestWay(long Id, long[] Nodes, params string[] Tags);

/// <summary>A made-up relation for a test map file: its member ways, each with its role ("outer").</summary>
internal sealed record TestRelation(long Id, (long Way, string Role)[] Members, params string[] Tags);

/// <summary>Writes small .osm.pbf files the way OpenStreetMap does: a header block, then the nodes (dense), the ways and the relations.</summary>
internal static class PbfFiles
{
    public static void Write(string path, IReadOnlyList<TestNode> nodes, IReadOnlyList<TestWay> ways, bool sorted = true, bool zlib = true, IReadOnlyList<TestRelation>? relations = null)
    {
        using var file = File.Create(path);
        var header = new Proto();
        header.Text(4, "OsmSchema-V0.6");
        header.Text(4, "DenseNodes");
        if (sorted)
        {
            header.Text(5, "Sort.Type_then_ID");
        }

        WriteBlob(file, "OSMHeader", header.ToArray(), zlib);
        if (nodes.Count > 0)
        {
            WriteBlob(file, "OSMData", NodeBlock(nodes), zlib);
        }

        if (ways.Count > 0)
        {
            WriteBlob(file, "OSMData", WayBlock(ways), zlib);
        }

        if (relations is not null)
        {
            WriteBlob(file, "OSMData", RelationBlock(relations), zlib);
        }
    }

    private static byte[] NodeBlock(IReadOnlyList<TestNode> nodes)
    {
        var strings = new Strings();
        var dense = new Proto();
        var ids = new Proto();
        var lats = new Proto();
        var lons = new Proto();
        var tags = new Proto();
        long id = 0, lat = 0, lon = 0;
        foreach (var node in nodes)
        {
            var nodeLat = (long)Math.Round(node.Lat * 1e7);           // granularity 100 nanodegrees
            var nodeLon = (long)Math.Round(node.Lon * 1e7);
            ids.Signed(node.Id - id);
            lats.Signed(nodeLat - lat);
            lons.Signed(nodeLon - lon);
            (id, lat, lon) = (node.Id, nodeLat, nodeLon);
            foreach (var tag in node.Tags)
            {
                var (key, value) = Split(tag);
                tags.Number((ulong)strings.Of(key));
                tags.Number((ulong)strings.Of(value));
            }

            tags.Number(0);
        }

        dense.Bytes(1, ids.ToArray());
        dense.Bytes(8, lats.ToArray());
        dense.Bytes(9, lons.ToArray());
        dense.Bytes(10, tags.ToArray());
        var group = new Proto();
        group.Bytes(2, dense.ToArray());
        return Block(strings, group);
    }

    private static byte[] WayBlock(IReadOnlyList<TestWay> ways)
    {
        var strings = new Strings();
        var group = new Proto();
        foreach (var way in ways)
        {
            var keys = new Proto();
            var values = new Proto();
            foreach (var tag in way.Tags)
            {
                var (key, value) = Split(tag);
                keys.Number((ulong)strings.Of(key));
                values.Number((ulong)strings.Of(value));
            }

            var refs = new Proto();
            long previous = 0;
            foreach (var node in way.Nodes)
            {
                refs.Signed(node - previous);
                previous = node;
            }

            var message = new Proto();
            message.Field(1, (ulong)way.Id);
            message.Bytes(2, keys.ToArray());
            message.Bytes(3, values.ToArray());
            message.Bytes(8, refs.ToArray());
            group.Bytes(3, message.ToArray());
        }

        return Block(strings, group);
    }

    private static byte[] RelationBlock(IReadOnlyList<TestRelation> relations)
    {
        const ulong wayMember = 1;
        var strings = new Strings();
        var group = new Proto();
        foreach (var relation in relations)
        {
            var keys = new Proto();
            var values = new Proto();
            foreach (var tag in relation.Tags)
            {
                var (key, value) = Split(tag);
                keys.Number((ulong)strings.Of(key));
                values.Number((ulong)strings.Of(value));
            }

            var roles = new Proto();
            var ids = new Proto();
            var kinds = new Proto();
            long previous = 0;
            foreach (var (way, role) in relation.Members)
            {
                roles.Number((ulong)strings.Of(role));
                ids.Signed(way - previous);
                kinds.Number(wayMember);
                previous = way;
            }

            var message = new Proto();
            message.Field(1, (ulong)relation.Id);
            message.Bytes(2, keys.ToArray());
            message.Bytes(3, values.ToArray());
            message.Bytes(8, roles.ToArray());
            message.Bytes(9, ids.ToArray());
            message.Bytes(10, kinds.ToArray());
            group.Bytes(4, message.ToArray());
        }

        return Block(strings, group);
    }

    private static byte[] Block(Strings strings, Proto group)
    {
        var table = new Proto();
        foreach (var text in strings.All)
        {
            table.Bytes(1, Encoding.UTF8.GetBytes(text));
        }

        var block = new Proto();
        block.Bytes(1, table.ToArray());
        block.Bytes(2, group.ToArray());
        return block.ToArray();
    }

    private static void WriteBlob(Stream file, string type, byte[] data, bool zlib)
    {
        var blob = new Proto();
        if (zlib)
        {
            using var packed = new MemoryStream();
            using (var deflate = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
            {
                deflate.Write(data);
            }

            blob.Field(2, (ulong)data.Length);
            blob.Bytes(3, packed.ToArray());
        }
        else
        {
            blob.Bytes(1, data);
        }

        var blobBytes = blob.ToArray();
        var header = new Proto();
        header.Text(1, type);
        header.Field(3, (ulong)blobBytes.Length);
        var headerBytes = header.ToArray();
        var size = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(size, headerBytes.Length);
        file.Write(size);
        file.Write(headerBytes);
        file.Write(blobBytes);
    }

    private static (string Key, string Value) Split(string tag)
    {
        var at = tag.IndexOf('=', StringComparison.Ordinal);
        return (tag[..at], tag[(at + 1)..]);
    }

    /// <summary>The block's string table; number 0 stays empty, as in real files (0 ends a node's tags).</summary>
    private sealed class Strings
    {
        private readonly Dictionary<string, int> numbers = [];

        public List<string> All { get; } = [""];

        public int Of(string text)
        {
            if (!numbers.TryGetValue(text, out var number))
            {
                number = All.Count;
                numbers[text] = number;
                All.Add(text);
            }

            return number;
        }
    }

    /// <summary>Writes protocol buffer fields.</summary>
    private sealed class Proto
    {
        private readonly MemoryStream bytes = new();

        public void Number(ulong value)
        {
            while (value >= 0x80)
            {
                bytes.WriteByte((byte)(value | 0x80));
                value >>= 7;
            }

            bytes.WriteByte((byte)value);
        }

        public void Signed(long value) => Number((ulong)((value << 1) ^ (value >> 63)));

        public void Field(int field, ulong value)
        {
            Number((ulong)(field << 3));
            Number(value);
        }

        public void Bytes(int field, byte[] value)
        {
            Number((ulong)((field << 3) | 2));
            Number((ulong)value.Length);
            bytes.Write(value);
        }

        public void Text(int field, string value) => Bytes(field, Encoding.UTF8.GetBytes(value));

        public byte[] ToArray() => bytes.ToArray();
    }
}
