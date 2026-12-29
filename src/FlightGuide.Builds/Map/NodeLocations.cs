using System.Numerics;

namespace FlightGuide.Builds.Map;

/// <summary>
/// The nodes the map's lines and outlines need, and where they are. First every needed node id is marked (from any thread), then
/// <see cref="Freeze"/> numbers them, then their locations are filled in as the nodes go by, and looked up for each way.
/// A mark is one bit per possible id, in pages that only exist where needed ids are; a location is 8 bytes per needed node.
/// </summary>
internal sealed class NodeLocations
{
    public const int BytesPerNode = sizeof(long);

    private const int PageShift = 26;                                   // 64 million ids per page of 8 MB
    private const long PageMask = (1L << PageShift) - 1;
    private const int WordsPerPage = 1 << (PageShift - 6);
    private const int WordsPerCount = 8;                               // a running count every 512 ids
    private const int ChunkShift = 27;                                  // locations in chunks of 128 million (1 GB)
    private const long Missing = long.MinValue;

    private readonly Lock gate = new();
    private long[]?[] pages = new long[]?[64];
    private long[]?[]? counts;                                          // per page: needed ids before each group of 8 words
    private long[]? pageStarts;
    private long[][] locations = [];

    /// <summary>How many nodes are needed (after <see cref="Freeze"/>).</summary>
    public long Count { get; private set; }

    /// <summary>Marks a node as needed. Safe to call from several threads at once.</summary>
    public void Need(long id)
    {
        if (id < 0)
        {
            return;
        }

        var page = Page(id);
        var word = (int)((id & PageMask) >> 6);
        Interlocked.Or(ref page[word], 1L << (int)(id & 63));
    }

    /// <summary>Numbers the needed nodes and makes room for their locations. No more <see cref="Need"/> after this.</summary>
    public void Freeze()
    {
        counts = new long[]?[pages.Length];
        pageStarts = new long[pages.Length];
        long total = 0;
        for (var p = 0; p < pages.Length; p++)
        {
            pageStarts[p] = total;
            if (pages[p] is not { } page)
            {
                continue;
            }

            var pageCounts = new long[WordsPerPage / WordsPerCount];
            long inPage = 0;
            for (var w = 0; w < WordsPerPage; w++)
            {
                if (w % WordsPerCount == 0)
                {
                    pageCounts[w / WordsPerCount] = inPage;
                }

                inPage += BitOperations.PopCount((ulong)page[w]);
            }

            counts[p] = pageCounts;
            total += inPage;
        }

        Count = total;
        var chunks = (int)((total + (1L << ChunkShift) - 1) >> ChunkShift);
        locations = new long[chunks][];
        for (var c = 0; c < chunks; c++)
        {
            var size = (int)Math.Min(1L << ChunkShift, total - ((long)c << ChunkShift));
            locations[c] = new long[size];
            Array.Fill(locations[c], Missing);
        }
    }

    /// <summary>Stores where a node is, when it is needed; lat and lon in 1e-7 degrees. Safe from several threads (each node once).</summary>
    public void Found(long id, int lat, int lon)
    {
        var index = IndexOf(id);
        if (index >= 0)
        {
            locations[index >> ChunkShift][index & ((1L << ChunkShift) - 1)] = ((long)lat << 32) | (uint)lon;
        }
    }

    /// <summary>Where a node is, in 1e-7 degrees; false when it was not needed or not in the file.</summary>
    public bool TryGet(long id, out int lat, out int lon)
    {
        var index = IndexOf(id);
        var location = index >= 0 ? locations[index >> ChunkShift][index & ((1L << ChunkShift) - 1)] : Missing;
        lat = (int)(location >> 32);
        lon = (int)location;
        return location != Missing;
    }

    /// <summary>The number of a needed node, counted from 0 in id order; -1 when it is not needed.</summary>
    private long IndexOf(long id)
    {
        if (id < 0 || counts is null || pageStarts is null)
        {
            return -1;
        }

        var p = id >> PageShift;
        if (p >= pages.Length || pages[p] is not { } page)
        {
            return -1;
        }

        var bit = id & PageMask;
        var word = (int)(bit >> 6);
        var mask = 1L << (int)(bit & 63);
        if ((page[word] & mask) == 0)
        {
            return -1;
        }

        var first = word - (word % WordsPerCount);
        var index = pageStarts[p] + counts[p]![word / WordsPerCount];
        for (var w = first; w < word; w++)
        {
            index += BitOperations.PopCount((ulong)page[w]);
        }

        return index + BitOperations.PopCount((ulong)(page[word] & (mask - 1)));
    }

    private long[] Page(long id)
    {
        var p = id >> PageShift;
        var known = Volatile.Read(ref pages);
        if (p < known.Length && known[p] is { } page)
        {
            return page;
        }

        lock (gate)
        {
            if (p >= pages.Length)
            {
                var bigger = new long[]?[Math.Max(pages.Length * 2, (int)p + 1)];
                Array.Copy(pages, bigger, pages.Length);
                Volatile.Write(ref pages, bigger);
            }

            return pages[p] ??= new long[WordsPerPage];
        }
    }
}
