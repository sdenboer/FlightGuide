using FlightGuide.Core.Domain.Data;
using FlightGuide.Data;
using FlightGuide.Downloads;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Downloads;

public sealed class DataDownloadsTests : IDisposable
{
    private readonly PublishedData data = new();
    private readonly List<DownloadProgress> said = [];

    public void Dispose() => data.Dispose();

    [Fact]
    public void Every_data_file_comes_out_the_same_as_it_was_built()
    {
        data.Pack();

        Download(DataKind.Map);
        Download(DataKind.Wikipedia);
        Download(DataKind.Borders);

        Assert.True(data.PartsOf(DataKind.Map).Length > 1);
        Assert.Equal(File.ReadAllBytes(data.Builder.Map), File.ReadAllBytes(data.User.Map));
        Assert.Equal(File.ReadAllBytes(data.Builder.Wikipedia), File.ReadAllBytes(data.User.Wikipedia));
        Assert.Equal(File.ReadAllBytes(data.Builder.Borders), File.ReadAllBytes(data.User.Borders));
        Assert.Empty(Directory.GetFiles(data.User.Downloads));
    }

    [Fact]
    public void After_a_download_there_is_nothing_newer()
    {
        data.Pack();
        Assert.All(data.Downloads.Published(), file => Assert.True(file.IsNewerThan(null)));

        Download(DataKind.Map);
        Download(DataKind.Borders);

        var here = new DataFilesOnDisk(data.User.Map, data.User.Wikipedia, data.User.Borders, data.User.BordersBuilt).Read();
        Assert.False(Online(DataKind.Map).IsNewerThan(here.Map.Built));
        Assert.False(Online(DataKind.Borders).IsNewerThan(here.Borders.Built));
    }

    [Theory]
    [InlineData("2026-12-28 15:34", true)]
    [InlineData("2026-12-28 15:35", false)]
    [InlineData("2027-01-01 00:00", false)]
    public void Only_a_later_build_is_newer(string here, bool isNewer) =>
        Assert.Equal(isNewer, new PublishedFile(DataKind.Map, PublishedData.Built, 1).IsNewerThan(here));

    [Fact]
    public void A_stopped_download_goes_on_where_it_was()
    {
        data.Pack();
        var parts = data.PartsOf(DataKind.Map);
        Directory.CreateDirectory(data.User.Downloads);
        File.Copy(Path.Combine(data.GitHubFolder, parts[0]), Path.Combine(data.User.Downloads, parts[0]));
        File.WriteAllBytes(Path.Combine(data.User.Downloads, parts[1] + ".part"), File.ReadAllBytes(Path.Combine(data.GitHubFolder, parts[1]))[..400]);

        Download(DataKind.Map);

        Assert.DoesNotContain(data.Asked, asked => asked.Name == parts[0]);
        Assert.Contains((parts[1], 400), data.Asked);
        Assert.Equal(File.ReadAllBytes(data.Builder.Map), File.ReadAllBytes(data.User.Map));
    }

    [Fact]
    public void A_lost_connection_is_said_in_plain_words()
    {
        data.Pack();
        File.Delete(Path.Combine(data.GitHubFolder, data.PartsOf(DataKind.Map)[1]));

        var problem = Assert.Throws<InvalidOperationException>(() => Download(DataKind.Map));

        Assert.Equal("The connection was lost. Try again to go on where it stopped.", problem.Message);
        Assert.True(File.Exists(Path.Combine(data.User.Downloads, data.PartsOf(DataKind.Map)[0])));
    }

    [Fact]
    public void A_damaged_download_leaves_the_old_file_alone_and_starts_that_part_again()
    {
        data.Pack();
        Directory.CreateDirectory(data.User.Data);
        File.WriteAllText(data.User.Map, "the old map");
        var part = Path.Combine(data.GitHubFolder, data.PartsOf(DataKind.Map)[0]);
        var good = File.ReadAllBytes(part);
        File.WriteAllBytes(part, new byte[good.Length]);

        var problem = Assert.Throws<InvalidOperationException>(() => Download(DataKind.Map));

        Assert.Equal("The download was damaged. Try again.", problem.Message);
        Assert.Equal("the old map", File.ReadAllText(data.User.Map));

        File.WriteAllBytes(part, good);
        Download(DataKind.Map);
        Assert.Equal(File.ReadAllBytes(data.Builder.Map), File.ReadAllBytes(data.User.Map));
    }

    [Fact]
    public void Data_for_a_newer_flightguide_is_not_offered()
    {
        data.Pack();
        ChangeIndex(index => index with { Format = DataIndex.CurrentFormat + 1 });

        var problem = Assert.Throws<InvalidOperationException>(() => data.Downloads.Published());

        Assert.StartsWith("Update FlightGuide first", problem.Message);
    }

    [Fact]
    public void A_file_that_does_not_fit_is_not_downloaded()
    {
        data.Pack();
        ChangeIndex(index => index with { Files = [.. index.Files.Select(file => file with { Bytes = long.MaxValue / 2 })] });
        data.Asked.Clear();

        var problem = Assert.Throws<InvalidOperationException>(() => Download(DataKind.Map));

        Assert.EndsWith("GB free.", problem.Message);
        Assert.Equal([(DataIndex.FileName, 0)], data.Asked);
    }

    [Fact]
    public void A_file_that_is_bigger_than_announced_does_not_fill_the_disk()
    {
        data.Pack();
        ChangeIndex(index => index with { Files = [.. index.Files.Select(file => file with { Bytes = 10 })] });

        var problem = Assert.Throws<InvalidOperationException>(() => Download(DataKind.Map));

        Assert.Equal("The download is bigger than it should be.", problem.Message);
        Assert.True(new FileInfo(data.User.Map + ".new").Length <= 10);
        Assert.False(File.Exists(data.User.Map));
    }

    [Fact]
    public void A_name_that_points_to_another_folder_is_refused()
    {
        data.Pack();
        ChangeIndex(index => index with { Files = [.. index.Files.Select(file => file with { Parts = [new FilePart(@"..\FlightGuide.exe", 1, "")] })] });

        var problem = Assert.Throws<InvalidOperationException>(() => Download(DataKind.Map));

        Assert.StartsWith("Refusing", problem.Message);
    }

    [Fact]
    public void Without_data_online_it_says_so() =>
        Assert.Equal("There is no data online yet.", Assert.Throws<InvalidOperationException>(() => data.Downloads.Published()).Message);

    [Fact]
    public void Without_internet_it_says_so()
    {
        using var http = new HttpClient(new FakeHttpHandler((_, _) => throw new HttpRequestException("No such host is known.")));

        var problem = Assert.Throws<InvalidOperationException>(() => new DataDownloads(http, data.User, "http://test/").Published());

        Assert.StartsWith("GitHub does not answer", problem.Message);
    }

    private void Download(DataKind kind) => data.Downloads.Download(kind, said.Add);

    private PublishedFile Online(DataKind kind) => data.Downloads.Published().Single(file => file.Kind == kind);

    private void ChangeIndex(Func<DataIndex, DataIndex> change)
    {
        var path = Path.Combine(data.GitHubFolder, DataIndex.FileName);
        File.WriteAllText(path, change(DataIndex.Read(File.ReadAllText(path))).Write());
    }
}
