using Microsoft.Data.Sqlite;

namespace FlightGuide.Tests.App;

public sealed class FileSwapTests : IDisposable
{
    private static readonly TimeSpan LookupTakes = TimeSpan.FromMilliseconds(300);

    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-swap-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task A_new_file_waits_for_the_lookup_that_has_the_old_one_open()
    {
        var target = Path.Combine(folder, "map.sqlite");
        var newFile = target + ".new";
        await File.WriteAllTextAsync(newFile, "new");
        using var lookup = new SqliteConnection($"Data Source={target};Pooling=False");
        lookup.Open();

        var swap = Task.Run(() => FileSwap.Replace(newFile, target));
        await Task.Delay(LookupTakes);
        await lookup.CloseAsync();
        await swap;

        Assert.Equal("new", await File.ReadAllTextAsync(target));
    }
}
