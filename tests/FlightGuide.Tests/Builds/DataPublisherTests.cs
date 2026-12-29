using FlightGuide.Builds.Publishing;
using FlightGuide.Core.Domain.Data;
using FlightGuide.Downloads;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Builds;

public sealed class DataPublisherTests : IDisposable
{
    private const string Later = "2027-01-02 10:00";
    private const string EvenLater = "2027-02-03 11:00";

    private readonly PublishedData data = new();
    private readonly FakeDataRelease release = new();
    private readonly List<string> said = [];

    public void Dispose() => data.Dispose();

    [Fact]
    public void The_index_goes_last()
    {
        Publish();

        Assert.Equal(DataIndex.FileName, release.Uploaded[^1]);
        Assert.Equal(PublishedData.Built, OnlineBuild(DataKind.Map));
        Assert.All(data.PartsOf(DataKind.Map), part => Assert.Contains(part, release.Names));
        Assert.Contains(GitHubFiles.LicencesFileName, release.Names);
    }

    [Fact]
    public void Without_a_yes_nothing_goes_online()
    {
        Publisher.Publish(said.Add, _ => false);

        Assert.Null(release.Files());
        Assert.Equal("stopped: nothing is changed on GitHub", said[^1]);
    }

    [Fact]
    public void Only_what_was_built_again_is_uploaded()
    {
        Publish();
        release.Uploaded.Clear();
        PublishedData.MakeDatabase(data.Builder.Wikipedia, Later);

        Publish();

        Assert.Equal(
            [.. data.PartsOf(DataKind.Wikipedia), GitHubFiles.LicencesFileName, DataPublisher.PreviousIndexFileName, DataIndex.FileName],
            release.Uploaded);
        Assert.Equal(Later, OnlineBuild(DataKind.Wikipedia));
    }

    [Fact]
    public void Nothing_new_asks_nothing()
    {
        Publish();
        release.Uploaded.Clear();

        Publisher.Publish(said.Add, _ => throw new InvalidOperationException("It asked."));

        Assert.Empty(release.Uploaded);
    }

    [Fact]
    public void After_a_lost_connection_users_keep_what_was_online_and_the_next_try_goes_on()
    {
        Publish();
        PublishedData.MakeDatabase(data.Builder.Map, Later);
        data.Pack();
        var parts = data.PartsOf(DataKind.Map);
        release.FailsAt = parts[^1];

        Assert.Throws<InvalidOperationException>(Publish);
        Assert.Equal(PublishedData.Built, OnlineBuild(DataKind.Map));

        release.FailsAt = null;
        release.Uploaded.Clear();
        Publish();

        Assert.Equal(Later, OnlineBuild(DataKind.Map));
        Assert.DoesNotContain(parts[0], release.Uploaded);
    }

    [Fact]
    public void A_damaged_part_is_not_put_online()
    {
        Publish();
        PublishedData.MakeDatabase(data.Builder.Map, Later);
        data.Pack();
        release.Damages = data.PartsOf(DataKind.Map)[0];

        var problem = Assert.Throws<InvalidOperationException>(Publish);

        Assert.StartsWith("Not complete on GitHub: map-2027-01-02-1000.part1.", problem.Message);
        Assert.Equal(PublishedData.Built, OnlineBuild(DataKind.Map));
    }

    [Fact]
    public void An_older_file_than_the_one_online_is_refused()
    {
        PublishedData.MakeDatabase(data.Builder.Map, Later);
        Publish();
        PublishedData.MakeDatabase(data.Builder.Map, PublishedData.Built);

        var problem = Assert.Throws<InvalidOperationException>(Publish);

        Assert.Equal($"Map: the one on GitHub ({Later}) is newer than yours ({PublishedData.Built}).", problem.Message);
    }

    [Fact]
    public void Undo_goes_back_to_the_version_before()
    {
        Publish();
        PublishedData.MakeDatabase(data.Builder.Map, Later);
        Publish();

        Publisher.Undo(said.Add, _ => true);

        Assert.Equal(PublishedData.Built, OnlineBuild(DataKind.Map));
        Assert.All(OnlineIndex().Files.SelectMany(file => file.Parts), part => Assert.Contains(part.Name, release.Names));
    }

    [Fact]
    public void Undo_needs_a_version_before()
    {
        Publish();

        Assert.Throws<InvalidOperationException>(() => Publisher.Undo(said.Add, _ => true));
    }

    [Fact]
    public void Only_the_version_before_stays_beside_the_newest()
    {
        Publish();
        var oldest = data.PartsOf(DataKind.Map);
        PublishedData.MakeDatabase(data.Builder.Map, Later);
        Publish();
        var before = data.PartsOf(DataKind.Map);
        PublishedData.MakeDatabase(data.Builder.Map, EvenLater);

        Publish();

        Assert.Empty(release.Names.Intersect(oldest));
        Assert.All(before.Concat(data.PartsOf(DataKind.Map)), part => Assert.Contains(part, release.Names));
    }

    [Fact]
    public void Reads_what_github_says_about_the_files()
    {
        const string answer = """
            {"tag_name": "data", "assets": [
              {"name": "map.part1", "size": 12, "digest": "sha256:ab12", "state": "uploaded"},
              {"name": "old.part1", "size": 3, "digest": null}]}
            """;

        Assert.Equal([new OnlineFile("map.part1", 12, "ab12"), new OnlineFile("old.part1", 3, null)], GitHubRelease.FilesIn(answer));
    }

    private DataPublisher Publisher => new(data.Builder, data.Packer, release);

    private void Publish() => Publisher.Publish(said.Add, _ => true);

    private DataIndex OnlineIndex() => DataIndex.Read(release.ReadText(DataIndex.FileName));

    private string OnlineBuild(DataKind kind) => OnlineIndex().Files.Single(file => file.Kind == kind).Built;
}
