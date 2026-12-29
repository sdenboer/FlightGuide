namespace FlightGuide.Builds.Map;

/// <summary>
/// Reads protocol buffers, the compact format OpenStreetMap's .osm.pbf files are made of: fields of numbers and byte strings,
/// each with a field number. Only what the map build needs; it reads in place, without copying.
/// </summary>
internal ref struct ProtoReader
{
    public const int Varint = 0;
    public const int Fixed64 = 1;
    public const int LengthDelimited = 2;
    public const int Fixed32 = 5;

    private readonly ReadOnlySpan<byte> data;
    private int position;

    public ProtoReader(ReadOnlySpan<byte> data)
    {
        this.data = data;
        position = 0;
    }

    public readonly bool More => position < data.Length;

    /// <summary>Where the reader is in its bytes: with <see cref="BytesRange"/> a field can be found again later.</summary>
    public readonly int Position => position;

    /// <summary>The next field: its number and how it is written.</summary>
    public (int Field, int WireType) Next()
    {
        var key = ReadVarint();
        return ((int)(key >> 3), (int)(key & 7));
    }

    public ulong ReadVarint()
    {
        ulong value = 0;
        for (var shift = 0; shift < 64; shift += 7)
        {
            var next = data[position++];
            value |= (ulong)(next & 0x7F) << shift;
            if (next < 0x80)
            {
                return value;
            }
        }

        throw new InvalidDataException("A number in the map file is too long.");
    }

    public long ReadInt64() => (long)ReadVarint();

    public int ReadInt32() => (int)ReadVarint();

    /// <summary>A signed number written zigzag ("sint64"): 0, -1, 1, -2 ... become 0, 1, 2, 3 ...</summary>
    public long ReadSigned()
    {
        var value = ReadVarint();
        return (long)(value >> 1) ^ -(long)(value & 1);
    }

    public ReadOnlySpan<byte> ReadBytes()
    {
        var (start, length) = BytesRange();
        return data.Slice(start, length);
    }

    /// <summary>Where a byte string starts in the reader's bytes, and how long it is; the reader moves past it.</summary>
    public (int Start, int Length) BytesRange()
    {
        var length = checked((int)ReadVarint());
        var start = position;
        if (length < 0 || start + length > data.Length)
        {
            throw new InvalidDataException("A part of the map file is cut off.");
        }

        position += length;
        return (start, length);
    }

    public void Skip(int wireType)
    {
        switch (wireType)
        {
            case Varint:
                ReadVarint();
                break;
            case Fixed64:
                position += 8;
                break;
            case LengthDelimited:
                BytesRange();
                break;
            case Fixed32:
                position += 4;
                break;
            default:
                throw new InvalidDataException($"The map file has a field of an unknown kind ({wireType}).");
        }
    }
}
