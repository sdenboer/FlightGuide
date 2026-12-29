using FlightGuide.Builds;

namespace FlightGuide.Tests.Builds;

public sealed class DataCountsTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-counts-");

    private string DataFile => Path.Combine(folder.FullName, "data");

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void The_map_also_counts_a_filter_that_found_nothing()
    {
        using (var db = Database.CreateNew(DataFile))
        {
            db.SaveInfo("counts", """{"castles":3}""");
            db.SaveInfo("dishes", """["castles","caves"]""");
        }

        Assert.Equal(new Dictionary<string, long> { ["castles"] = 3, ["caves"] = 0 }, DataCounts.OfMap(DataFile));
    }

    [Fact]
    public void Wikipedia_counts_its_articles_and_what_belongs_to_them()
    {
        using (var db = Database.CreateNew(DataFile))
        {
            db.Run("CREATE TABLE articles (title TEXT, score REAL)");
            db.Run("CREATE TABLE types (type TEXT)");
            db.Run("CREATE TABLE atlas_obscura (qid TEXT)");
            db.Run("INSERT INTO articles VALUES ('Utrecht', 5), ('Lek', NULL)");
            db.Run("INSERT INTO types VALUES ('battle')");
        }

        Assert.Equal(
            new Dictionary<string, long> { ["articles"] = 2, ["types"] = 1, ["Atlas Obscura places"] = 0, ["places with a fame score"] = 1 },
            DataCounts.OfWikipedia(DataFile));
    }

    [Fact]
    public void Borders_count_regions_and_landscapes_apart()
    {
        File.WriteAllText(DataFile, """[{"region":"Utrecht"},{"region":"Gelderland"},{"isLandscape":true}]""");

        Assert.Equal(new Dictionary<string, long> { ["regions"] = 2, ["landscapes"] = 1 }, DataCounts.OfBorders(DataFile));
    }
}
