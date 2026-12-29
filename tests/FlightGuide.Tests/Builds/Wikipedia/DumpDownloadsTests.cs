using System.Net;
using FlightGuide.Builds.Wikipedia;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Builds.Wikipedia;

/// <summary>When a Wikipedia dump is downloaded, and when the copy on the disk is good enough.</summary>
public sealed class DumpDownloadsTests : IDisposable
{
    private static readonly DateTimeOffset FirstDump = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset NextDump = new(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-dumps");
    private readonly List<HttpMethod> asked = [];
    private readonly DumpDownloads dumps;
    private Func<HttpResponseMessage> server = () => Dump("first", FirstDump);

    public DumpDownloadsTests()
    {
        var http = new HttpClient(new FakeHttpHandler((request, _) =>
        {
            asked.Add(request.Method);
            return server();
        }));
        dumps = new DumpDownloads(http, folder.FullName, _ => { });
    }

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public async Task The_first_time_it_is_downloaded_and_a_fresh_copy_is_not_asked_about()
    {
        var path = await EnsureAsync();
        await EnsureAsync();

        Assert.Equal("nlwiki-latest-page.sql.gz", Path.GetFileName(path));
        Assert.Equal("first", File.ReadAllText(path));
        Assert.Equal([HttpMethod.Get], asked);
    }

    [Fact]
    public async Task An_older_copy_is_only_downloaded_again_when_there_is_a_newer_dump()
    {
        MakeOld(await EnsureAsync());
        await EnsureAsync();
        Assert.Equal([HttpMethod.Get, HttpMethod.Head], asked);

        server = () => Dump("next", NextDump);
        var path = await EnsureAsync();

        Assert.Equal("next", File.ReadAllText(path));
        Assert.Equal([HttpMethod.Get, HttpMethod.Head, HttpMethod.Head, HttpMethod.Get], asked);
    }

    [Fact]
    public async Task Without_internet_the_older_copy_is_used()
    {
        MakeOld(await EnsureAsync());
        server = () => throw new HttpRequestException("no internet");

        var path = await EnsureAsync();

        Assert.Equal("first", File.ReadAllText(path));
    }

    [Fact]
    public async Task A_download_that_is_cut_off_leaves_the_older_copy_whole()
    {
        var path = await EnsureAsync();
        MakeOld(path);
        server = () => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(LinesAsTheyCome.ThenLost("ne")) { Headers = { LastModified = NextDump } },
        };

        await Assert.ThrowsAsync<IOException>(EnsureAsync);

        Assert.Equal("first", File.ReadAllText(path));
    }

    private Task<string> EnsureAsync() => dumps.EnsureAsync("nl", "page", CancellationToken.None);

    private static void MakeOld(string path) => File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-2));

    private static HttpResponseMessage Dump(string text, DateTimeOffset date) =>
        new(HttpStatusCode.OK) { Content = new StringContent(text) { Headers = { LastModified = date } } };
}
