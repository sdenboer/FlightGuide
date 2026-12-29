using System.Net;
using System.Net.Http.Headers;
using FlightGuide.Builds.Map;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Builds.Map;

public class PlanetDownloadTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-planet");
    private readonly List<string> said = [];

    public void Dispose() => folder.Delete(recursive: true);

    private string Planet => Path.Combine(folder.FullName, "planet-latest.osm.pbf");

    [Fact]
    public async Task A_fresh_download_ends_as_the_world_map_file_without_a_part_file()
    {
        using var http = new HttpClient(new FakeHttpHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent("0123456789"u8.ToArray()) }));

        await new PlanetDownload(http, Planet, said.Add, "http://test/planet").RunAsync(CancellationToken.None);

        Assert.Equal("0123456789", File.ReadAllText(Planet));
        Assert.False(File.Exists(Planet + ".part"));
    }

    [Fact]
    public async Task A_stopped_download_carries_on_from_the_part_file()
    {
        File.WriteAllText(Planet + ".part", "01234");
        File.WriteAllText(Planet + ".part.size", "10");
        RangeHeaderValue? asked = null;
        using var http = new HttpClient(new FakeHttpHandler((request, _) =>
        {
            asked = request.Headers.Range;
            return Rest("56789", from: 5, size: 10);
        }));

        await new PlanetDownload(http, Planet, said.Add, "http://test/planet").RunAsync(CancellationToken.None);

        Assert.Equal(5, asked!.Ranges.Single().From);
        Assert.Equal("0123456789", File.ReadAllText(Planet));
        Assert.Equal([Planet], Directory.GetFiles(folder.FullName));
    }

    [Theory]
    [InlineData("10")]                                                     // last week's file was smaller
    [InlineData(null)]                                                     // stopped by a FlightGuide that did not write the size down
    public async Task A_part_of_another_world_map_file_is_not_carried_on_with(string? sizeOfThePart)
    {
        File.WriteAllText(Planet + ".part", "01234");
        if (sizeOfThePart is not null)
        {
            File.WriteAllText(Planet + ".part.size", sizeOfThePart);
        }

        using var http = new HttpClient(new FakeHttpHandler((request, _) => request.Headers.Range is null
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent("abcdefghijkl"u8.ToArray()) }
            : Rest("fghijkl", from: 5, size: 12)));

        await new PlanetDownload(http, Planet, said.Add, "http://test/planet").RunAsync(CancellationToken.None);

        Assert.Equal("abcdefghijkl", File.ReadAllText(Planet));
    }

    [Fact]
    public async Task A_part_that_is_bigger_than_the_file_on_the_server_is_not_carried_on_with()
    {
        File.WriteAllText(Planet + ".part", "0123456789");
        File.WriteAllText(Planet + ".part.size", "12");
        using var http = new HttpClient(new FakeHttpHandler((request, _) => request.Headers.Range is null
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent("abc"u8.ToArray()) }
            : new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable)));

        await new PlanetDownload(http, Planet, said.Add, "http://test/planet").RunAsync(CancellationToken.None);

        Assert.Equal("abc", File.ReadAllText(Planet));
    }

    [Fact]
    public async Task A_busy_server_does_not_cost_the_part_that_is_already_here()
    {
        File.WriteAllText(Planet + ".part", "01234");
        File.WriteAllText(Planet + ".part.size", "10");
        using var http = new HttpClient(new FakeHttpHandler((request, _) => new HttpResponseMessage(
            request.Headers.Range is null ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable)));

        await Assert.ThrowsAsync<HttpRequestException>(() => new PlanetDownload(http, Planet, said.Add, "http://test/planet").RunAsync(CancellationToken.None));

        Assert.Equal("01234", File.ReadAllText(Planet + ".part"));
    }

    [Fact]
    public async Task A_download_that_stops_writes_down_how_big_the_file_is()
    {
        using var http = new HttpClient(new FakeHttpHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StoppingContent(size: 10) }));

        await Assert.ThrowsAnyAsync<Exception>(() => new PlanetDownload(http, Planet, said.Add, "http://test/planet").RunAsync(CancellationToken.None));

        Assert.Equal("10", File.ReadAllText(Planet + ".part.size"));
    }

    private static HttpResponseMessage Rest(string bytes, long from, long size)
    {
        var content = new ByteArrayContent(System.Text.Encoding.ASCII.GetBytes(bytes));
        content.Headers.ContentRange = new ContentRangeHeaderValue(from, size - 1, size);
        return new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = content };
    }

    /// <summary>Says how big it is, and then the connection is lost.</summary>
    private sealed class StoppingContent : HttpContent
    {
        public StoppingContent(long size) => Headers.ContentLength = size;

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw new IOException("connection lost");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    [Fact]
    public async Task A_server_that_cannot_resume_starts_the_file_over()
    {
        File.WriteAllText(Planet + ".part", "xx");
        using var http = new HttpClient(new FakeHttpHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent("0123456789"u8.ToArray()) }));

        await new PlanetDownload(http, Planet, said.Add, "http://test/planet").RunAsync(CancellationToken.None);

        Assert.Equal("0123456789", File.ReadAllText(Planet));
    }

    [Fact]
    public async Task A_whole_download_that_could_not_replace_the_file_in_use_is_not_downloaded_again()
    {
        File.WriteAllText(Planet, "last month");
        var asked = 0;
        using var http = new HttpClient(new FakeHttpHandler((request, _) =>
        {
            asked++;
            return request.Headers.Range is null
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent("0123456789"u8.ToArray()) }
                : new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable);
        }));
        var download = new PlanetDownload(http, Planet, said.Add, "http://test/planet");
        using (OsmPbf.OpenToReadThrough(Planet))                             // the map is being built from it
        {
            await Assert.ThrowsAnyAsync<Exception>(() => download.RunAsync(CancellationToken.None));
        }

        await download.RunAsync(CancellationToken.None);

        Assert.Equal(1, asked);
        Assert.Equal("0123456789", File.ReadAllText(Planet));
        Assert.Equal([Planet], Directory.GetFiles(folder.FullName));
    }
}
