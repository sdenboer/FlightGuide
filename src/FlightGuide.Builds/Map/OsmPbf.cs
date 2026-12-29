using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace FlightGuide.Builds.Map;

/// <summary>One piece of an .osm.pbf file as it is on disk: "OSMHeader" or "OSMData", still compressed.</summary>
internal sealed record PbfBlob(string Type, byte[] Bytes);

/// <summary>A part of a relation: a way (or a node, or another relation) and what it is in there ("outer").</summary>
internal readonly record struct OsmMember(long Id, OsmMemberKind Kind, string Role);

/// <summary>The numbers are those of the file format.</summary>
internal enum OsmMemberKind
{
    Node = 0,
    Way = 1,
    Relation = 2,
}

/// <summary>What an entity in the map file gets handed to: a point (node), a line (way) or a group of those (relation), with its tags.</summary>
internal interface IOsmEntities
{
    bool WantsNodes { get; }

    bool WantsWays { get; }

    bool WantsRelations { get; }

    /// <summary>A node; lat and lon in 1e-7 degrees. keys and values are indexes into the block's strings.</summary>
    void Node(OsmBlock block, long id, int lat, int lon, ReadOnlySpan<int> keys, ReadOnlySpan<int> values);

    /// <summary>A way: the ids of its nodes in order.</summary>
    void Way(OsmBlock block, long id, ReadOnlySpan<int> keys, ReadOnlySpan<int> values, ReadOnlySpan<long> nodes);

    /// <summary>A relation: its members in order.</summary>
    void Relation(OsmBlock block, long id, ReadOnlySpan<int> keys, ReadOnlySpan<int> values, ReadOnlySpan<OsmMember> members);
}

/// <summary>
/// Reads OpenStreetMap's .osm.pbf files: a row of compressed blocks of about 8000 nodes, ways or relations each, which can be unpacked and
/// read on any core. See https://wiki.openstreetmap.org/wiki/PBF_Format.
/// </summary>
internal static class OsmPbf
{
    /// <summary>Positions are whole numbers of 1e-7 degrees.</summary>
    public const double UnitsPerDegree = 1e7;

    public const string HeaderBlob = "OSMHeader";
    public const string DataBlob = "OSMData";
    public const int FileBufferBytes = 1024 * 1024;

    private const int MaxHeaderSize = 64 * 1024;
    private const int MaxBlobSize = 32 * 1024 * 1024;
    private static readonly string[] KnownFeatures = ["OsmSchema-V0.6", "DenseNodes"];

    /// <summary>Opens a big file to read it from start to end.</summary>
    public static FileStream OpenToReadThrough(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read, FileBufferBytes, FileOptions.SequentialScan);

    /// <summary>The blobs of the file, one after the other. <paramref name="progress"/> gets the share read so far (0 to 1).</summary>
    public static IEnumerable<PbfBlob> Blobs(Stream file, Action<double>? progress = null, Func<bool>? stop = null)
    {
        var length = file.CanSeek ? file.Length : 0;
        var size = new byte[4];
        var lastShown = -1.0;
        while (stop?.Invoke() != true)
        {
            var got = file.ReadAtLeast(size, 4, throwOnEndOfStream: false);
            if (got == 0)
            {
                yield break;
            }

            if (got < 4)
            {
                throw new InvalidDataException("The map file ends in the middle of a block.");
            }

            var headerSize = BinaryPrimitives.ReadInt32BigEndian(size);
            if (headerSize is <= 0 or > MaxHeaderSize)
            {
                throw new InvalidDataException("This is not an .osm.pbf map file, or it is damaged.");
            }

            var header = new byte[headerSize];
            file.ReadExactly(header);
            var (type, dataSize) = ReadBlobHeader(header);
            if (dataSize is < 0 or > MaxBlobSize)
            {
                throw new InvalidDataException("A block of the map file is too big: the file is damaged.");
            }

            var bytes = new byte[dataSize];
            file.ReadExactly(bytes);
            if (progress is not null && length > 0)
            {
                var share = (double)file.Position / length;
                if (share - lastShown >= 0.001)
                {
                    lastShown = share;
                    progress(share);
                }
            }

            yield return new PbfBlob(type, bytes);
        }
    }

    /// <summary>The blob unpacked: the bytes of a header block or a data block.</summary>
    public static byte[] Unpack(PbfBlob blob)
    {
        var reader = new ProtoReader(blob.Bytes);
        var rawSize = -1;
        (int Start, int Length)? raw = null;
        (int Start, int Length)? zlib = null;
        while (reader.More)
        {
            var (field, wireType) = reader.Next();
            switch (field)
            {
                case 1:
                    raw = reader.BytesRange();
                    break;
                case 2:
                    rawSize = reader.ReadInt32();
                    break;
                case 3:
                    zlib = reader.BytesRange();
                    break;
                case 4 or 5 or 6 or 7:
                    throw new InvalidDataException("The map file is compressed in a way this app does not read (only zlib). Use the file from planet.openstreetmap.org or Geofabrik.");
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        if (raw is { } plain)
        {
            return blob.Bytes.AsSpan(plain.Start, plain.Length).ToArray();
        }

        if (zlib is not { } packed || rawSize < 0 || rawSize > MaxBlobSize)
        {
            throw new InvalidDataException("A block of the map file has no data.");
        }

        var unpacked = new byte[rawSize];
        using var source = new MemoryStream(blob.Bytes, packed.Start, packed.Length, writable: false);
        using var inflate = new ZLibStream(source, CompressionMode.Decompress);
        inflate.ReadExactly(unpacked);
        return unpacked;
    }

    /// <summary>Checks the file's header block: throws when the file needs a feature this reader lacks. True when it is sorted by type, then id.</summary>
    public static bool ReadHeader(byte[] header)
    {
        var reader = new ProtoReader(header);
        var sorted = false;
        while (reader.More)
        {
            var (field, wireType) = reader.Next();
            if (field is 4 or 5 && wireType == ProtoReader.LengthDelimited)
            {
                var feature = Encoding.UTF8.GetString(reader.ReadBytes());
                if (field == 4 && !KnownFeatures.Contains(feature))
                {
                    throw new InvalidDataException($"The map file needs \"{feature}\", which this app does not read.");
                }

                sorted |= feature == "Sort.Type_then_ID";
            }
            else
            {
                reader.Skip(wireType);
            }
        }

        return sorted;
    }

    private static (string Type, int DataSize) ReadBlobHeader(byte[] header)
    {
        var reader = new ProtoReader(header);
        var type = "";
        var dataSize = -1;
        while (reader.More)
        {
            var (field, wireType) = reader.Next();
            switch (field)
            {
                case 1:
                    type = Encoding.UTF8.GetString(reader.ReadBytes());
                    break;
                case 3:
                    dataSize = reader.ReadInt32();
                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        return (type, dataSize);
    }
}
