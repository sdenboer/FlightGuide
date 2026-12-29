using FlightGuide.Data;

namespace FlightGuide.Tests.Data;

public sealed class DataFilesOnDiskTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-files-");

    private string Map => Path.Combine(folder.FullName, "map.sqlite");

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void The_places_of_the_map_are_those_of_all_filters_together()
    {
        using (var db = Database.CreateNew(Map))
        {
            db.SaveInfo("counts", """{"castles":3,"caves":2}""");
        }

        var missing = Path.Combine(folder.FullName, "missing");

        Assert.Equal(5, new DataFilesOnDisk(Map, missing, missing, missing).Read().Map.Places);
    }
}
