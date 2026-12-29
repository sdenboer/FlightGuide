using System.IO.Compression;
using System.Net;
using System.Text;
using FlightGuide.Builds.Fame;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Builds.Fame;

public sealed class PageViewsTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-views");
    private int downloads;

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public async Task The_views_are_downloaded_once_and_only_those_asked_for_are_given()
    {
        var http = new HttpClient(new FakeHttpHandler((_, _) =>
        {
            downloads++;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Zipped("Entity,QRank\nQ64,9000\nQ1,50\nQ803,120\n")) };
        }));
        var pageViews = new PageViews(http, Path.Combine(folder.FullName, "downloads"), _ => { });

        await pageViews.OfAsync(new HashSet<string> { "Q64" }, CancellationToken.None);
        var views = await pageViews.OfAsync(new HashSet<string> { "Q64", "Q803", "Q999" }, CancellationToken.None);

        Assert.Equal(new Dictionary<string, double> { ["Q64"] = 9000, ["Q803"] = 120 }, views);
        Assert.Equal(1, downloads);
    }

    private static byte[] Zipped(string text)
    {
        using var bytes = new MemoryStream();
        using (var zip = new GZipStream(bytes, CompressionMode.Compress))
        {
            zip.Write(Encoding.UTF8.GetBytes(text));
        }

        return bytes.ToArray();
    }
}
