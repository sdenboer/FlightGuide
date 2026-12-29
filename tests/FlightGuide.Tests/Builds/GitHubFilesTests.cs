using FlightGuide.Builds.Publishing;
using FlightGuide.Core.Domain.Data;

namespace FlightGuide.Tests.Builds;

public sealed class GitHubFilesTests : IDisposable
{
    private readonly PublishedData data = new();

    public void Dispose() => data.Dispose();

    [Fact]
    public void No_part_is_bigger_than_github_takes()
    {
        data.Pack();

        Assert.All(Directory.GetFiles(data.GitHubFolder, "*.part*"), path => Assert.InRange(new FileInfo(path).Length, 1, PublishedData.MostBytesInAPart));
    }

    [Fact]
    public void Only_what_was_built_again_gets_new_parts()
    {
        data.Pack();
        var map = data.PartsOf(DataKind.Map);
        var wikipedia = data.PartsOf(DataKind.Wikipedia);
        PublishedData.MakeDatabase(data.Builder.Wikipedia, "2027-01-02 10:00");

        data.Pack();

        Assert.Equal(map, data.PartsOf(DataKind.Map));
        Assert.Empty(wikipedia.Intersect(data.PartsOf(DataKind.Wikipedia)));
        Assert.All(data.PartsOf(DataKind.Wikipedia), name => Assert.StartsWith("wikipedia-2027-01-02-1000", name));
    }

    [Fact]
    public void The_licence_of_the_map_goes_with_it()
    {
        data.Pack();

        Assert.Contains("Open Database License", File.ReadAllText(Path.Combine(data.GitHubFolder, GitHubFiles.LicencesFileName)));
    }

    [Fact]
    public void A_file_that_was_never_built_stops_it()
    {
        File.Delete(data.Builder.BordersBuilt);

        var problem = Assert.Throws<InvalidOperationException>(data.Pack);

        Assert.Equal("Borders is not built yet. Build it first.", problem.Message);
    }
}
