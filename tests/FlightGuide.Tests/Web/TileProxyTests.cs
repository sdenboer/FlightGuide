using System.Net;
using System.Net.Http.Headers;
using FlightGuide.Tests.Fakes;
using FlightGuide.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FlightGuide.Tests.Web;

public class TileProxyTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-tiles");
    private readonly List<string> asked = [];
    private string tileUrl = "";
    private HttpStatusCode answer = HttpStatusCode.OK;
    private string contentType = "image/png";
    private byte[] content = [1, 2, 3];

    private TileProxy Proxy() => new(folder.FullName, () => tileUrl, new FakeHttpHandler((request, _) =>
    {
        asked.Add(request.RequestUri!.ToString());
        return new HttpResponseMessage(answer)
        {
            Content = new ByteArrayContent(content) { Headers = { ContentType = new MediaTypeHeaderValue(contentType) } },
        };
    }));

    public void Dispose() => folder.Delete(recursive: true);

    private string TileFile(int z, int x, int y) => Path.Combine(folder.FullName, z.ToString(), x.ToString(), y + ".png");

    [Fact]
    public async Task A_tile_is_fetched_once_and_then_kept_for_a_week()
    {
        var proxy = Proxy();

        await proxy.TileAsync(10, 525, 336, CancellationToken.None);
        await proxy.TileAsync(10, 525, 336, CancellationToken.None);

        Assert.Equal(["https://tile.openstreetmap.org/10/525/336.png"], asked);
        Assert.True(File.Exists(TileFile(10, 525, 336)));
    }

    [Fact]
    public async Task The_tile_server_of_the_settings_is_used_when_there_is_one()
    {
        tileUrl = "https://tiles.example.com/{z}/{x}/{y}.png";

        await Proxy().TileAsync(3, 1, 2, CancellationToken.None);

        Assert.Equal(["https://tiles.example.com/3/1/2.png"], asked);
    }

    [Fact]
    public async Task A_tile_that_another_request_is_writing_is_still_shown()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(TileFile(5, 1, 1))!);
        using var otherRequest = new FileStream(TileFile(5, 1, 1) + ".part", FileMode.Create, FileAccess.Write, FileShare.None);

        var tile = await Proxy().TileAsync(5, 1, 1, CancellationToken.None);

        Assert.Equal([1, 2, 3], Assert.IsType<FileContentHttpResult>(tile).FileContents.ToArray());
    }

    [Fact]
    public async Task An_answer_that_is_not_an_image_is_not_passed_on_or_kept()
    {
        contentType = "text/html";

        var tile = await Proxy().TileAsync(5, 1, 1, CancellationToken.None);

        Assert.Equal(StatusCodes.Status502BadGateway, Assert.IsType<StatusCodeHttpResult>(tile).StatusCode);
        Assert.False(File.Exists(TileFile(5, 1, 1)));
    }

    [Fact]
    public async Task An_image_that_is_far_too_big_is_not_passed_on_or_kept()
    {
        content = new byte[5_000_001];

        var tile = await Proxy().TileAsync(5, 1, 1, CancellationToken.None);

        Assert.Equal(StatusCodes.Status502BadGateway, Assert.IsType<StatusCodeHttpResult>(tile).StatusCode);
        Assert.False(File.Exists(TileFile(5, 1, 1)));
    }

    [Fact]
    public async Task A_tile_outside_the_map_is_not_asked_for()
    {
        await Proxy().TileAsync(2, 4, 0, CancellationToken.None);
        await Proxy().TileAsync(25, 0, 0, CancellationToken.None);

        Assert.Empty(asked);
    }

    [Fact]
    public async Task An_old_tile_is_asked_for_again_and_kept_when_the_server_cannot_be_reached()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(TileFile(5, 1, 1))!);
        File.WriteAllBytes(TileFile(5, 1, 1), [9]);
        File.SetLastWriteTimeUtc(TileFile(5, 1, 1), DateTime.UtcNow.AddDays(-8));
        answer = HttpStatusCode.ServiceUnavailable;

        await Proxy().TileAsync(5, 1, 1, CancellationToken.None);

        Assert.Single(asked);
        Assert.Equal([9], File.ReadAllBytes(TileFile(5, 1, 1)));
    }
}
