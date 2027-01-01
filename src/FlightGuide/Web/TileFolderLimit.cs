namespace FlightGuide.Web;

/// <summary>Keeps the folder with the map's tiles from filling the disk: the tiles that were fetched longest ago go first.</summary>
internal sealed class TileFolderLimit(string folder, long mostBytes = TileFolderLimit.MostBytes)
{
    private const long MostBytes = 500_000_000;
    private const int TilesBetweenChecks = 500;              // looking through the whole folder for every tile would be slow

    private int tilesKept = -1;

    /// <summary>Looks at the first tile after the start, and then once in so many tiles.</summary>
    public void TileKept()
    {
        if (Interlocked.Increment(ref tilesKept) % TilesBetweenChecks == 0)
        {
            RemoveOldest();
        }
    }

    private void RemoveOldest()
    {
        var tiles = new DirectoryInfo(folder).GetFiles("*", SearchOption.AllDirectories);
        var tooMany = tiles.Sum(tile => tile.Length) - mostBytes;
        foreach (var tile in tiles.OrderBy(tile => tile.LastWriteTimeUtc))
        {
            if (tooMany <= 0)
            {
                return;
            }

            tooMany -= tile.Length;
            tile.Delete();
        }
    }
}
