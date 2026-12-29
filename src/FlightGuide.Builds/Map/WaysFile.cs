using System.Text;

namespace FlightGuide.Builds.Map;

/// <summary>A line or outline of the map, with the ids of its nodes: where those are is only known later.</summary>
/// <param name="Tags">What place it is; null when it is only a part of an area.</param>
internal sealed record MapWay(long Id, MapTags? Tags, long[] Nodes);

/// <summary>How the map build puts ways aside in a file: small, because there are many millions of them.</summary>
internal static class WaysFile
{
    public static void Write(BinaryWriter writer, long id, MapTags? tags, ReadOnlySpan<long> nodes)
    {
        writer.Write(id);
        writer.Write(tags is not null);
        if (tags is not null)
        {
            WriteTags(writer, tags);
        }

        writer.Write7BitEncodedInt(nodes.Length);
        long previous = 0;
        foreach (var node in nodes)
        {
            // Nodes next to each other often have ids close together: the difference is short to write, with its sign in the last bit.
            var difference = node - previous;
            writer.Write7BitEncodedInt64((difference << 1) ^ (difference >> 63));
            previous = node;
        }
    }

    public static IEnumerable<MapWay> Read(string path)
    {
        using var file = OsmPbf.OpenToReadThrough(path);
        using var reader = new BinaryReader(file, Encoding.UTF8);
        while (file.Position < file.Length)
        {
            yield return ReadWay(reader);
        }
    }

    private static void WriteTags(BinaryWriter writer, MapTags tags)
    {
        writer.Write(tags.Filter);
        writer.Write(tags.Type);
        writer.Write(tags.Name);
        writer.Write(tags.Extra ?? "");
        writer.Write(tags.Wikidata ?? "");
        writer.Write(tags.Wikipedia ?? "");
    }

    private static MapTags ReadTags(BinaryReader reader) => new(
        Filter: reader.ReadString(), Type: reader.ReadString(), Name: reader.ReadString(),
        Extra: ReadOptional(reader), Wikidata: ReadOptional(reader), Wikipedia: ReadOptional(reader));

    private static MapWay ReadWay(BinaryReader reader)
    {
        var id = reader.ReadInt64();
        var tags = reader.ReadBoolean() ? ReadTags(reader) : null;
        var nodes = new long[reader.Read7BitEncodedInt()];
        long previous = 0;
        for (var i = 0; i < nodes.Length; i++)
        {
            var written = reader.Read7BitEncodedInt64();
            previous += (long)((ulong)written >> 1) ^ -(written & 1);
            nodes[i] = previous;
        }

        return new MapWay(id, tags, nodes);
    }

    private static string? ReadOptional(BinaryReader reader) => reader.ReadString() is { Length: > 0 } text ? text : null;
}
