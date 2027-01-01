using FlightGuide.Web;

namespace FlightGuide.Tests.Web;

public sealed class TileFolderLimitTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-tile-limit");

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void The_oldest_tiles_go_when_the_folder_is_too_big()
    {
        AddTile("5/1/1.png", daysOld: 1);
        AddTile("5/1/2.png", daysOld: 3);
        AddTile("6/1/1.png", daysOld: 2);

        new TileFolderLimit(folder.FullName, mostBytes: 20).TileKept();

        Assert.Equal(["5/1/1.png", "6/1/1.png"], Tiles());
    }

    [Fact]
    public void Nothing_goes_while_the_tiles_fit()
    {
        AddTile("5/1/1.png", daysOld: 30);

        new TileFolderLimit(folder.FullName, mostBytes: 10).TileKept();

        Assert.Equal(["5/1/1.png"], Tiles());
    }

    /// <summary>A tile of 10 bytes.</summary>
    private void AddTile(string name, int daysOld)
    {
        var path = Path.Combine(folder.FullName, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[10]);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-daysOld));
    }

    private string[] Tiles() =>
        [.. folder.GetFiles("*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(folder.FullName, file.FullName).Replace('\\', '/')).Order(StringComparer.Ordinal)];
}
