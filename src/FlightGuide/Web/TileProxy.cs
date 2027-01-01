using FlightGuide.Core.Services.Logging;
using System.Net;

namespace FlightGuide.Web;

/// <summary>
/// The map's tiles, from OpenStreetMap's tile server (or the one in the settings), through this app, as its tile policy asks:
/// the app says what it is in the User-Agent, keeps every tile for at least 7 days (no new request before that), asks only for the
/// tiles the map shows right now (no pre-fetching, no bulk download) and serves from the cache when the server cannot be reached.
/// </summary>
internal sealed class TileProxy(string folder, Func<string> tileUrl, HttpMessageHandler? handler = null, ActivityLog? log = null)
{
    public const string OpenStreetMap = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";
    private const int MostDetailedZoom = 19;
    private const int MostBytesInATile = 5_000_000;
    private static readonly TimeSpan KeptFor = TimeSpan.FromDays(7);

    private readonly HttpClient http = Client(handler);
    private readonly TileFolderLimit limit = new(folder);

    private static HttpClient Client(HttpMessageHandler? handler)
    {
        var client = handler is null ? new HttpClient() : new HttpClient(handler);
        client.Timeout = TimeSpan.FromSeconds(15);
        client.MaxResponseContentBufferSize = MostBytesInATile;
        // One connection with many tiles at once is much quicker than a new connection for each tile.
        client.DefaultRequestVersion = HttpVersion.Version20;
        client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;
        client.DefaultRequestHeaders.UserAgent.ParseAdd(AppVersion.UserAgent);
        return client;
    }

    public async Task<IResult> TileAsync(int z, int x, int y, CancellationToken cancel)
    {
        if (z is < 0 or > MostDetailedZoom || x < 0 || y < 0 || x >= 1 << z || y >= 1 << z)
        {
            return Results.NotFound();
        }

        var path = Path.Combine(folder, z.ToString(), x.ToString(), y + ".png");
        var cached = File.Exists(path);
        if (cached && DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < KeptFor)
        {
            return Png(await File.ReadAllBytesAsync(path, cancel));
        }

        try
        {
            var url = Template().Replace("{z}", z.ToString()).Replace("{x}", x.ToString()).Replace("{y}", y.ToString());
            using var response = await http.GetAsync(url, cancel);
            response.EnsureSuccessStatusCode();
            if (!IsImage(response))
            {
                throw new HttpRequestException("The answer is not an image.");
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancel);
            await KeepAsync(path, bytes, cancel);
            return Png(bytes);
        }
        catch (Exception problem) when (problem is HttpRequestException or TaskCanceledException)
        {
            if (cancel.IsCancellationRequested)
            {
                return Results.StatusCode(StatusCodes.Status499ClientClosedRequest);
            }

            log?.Failure("Map tiles", $"{ServerName()}: {problem.Message}");
            return cached ? Png(await File.ReadAllBytesAsync(path, cancel)) : Results.StatusCode((int)HttpStatusCode.BadGateway);
        }
    }

    /// <summary>A tile that cannot be kept, because another request is just writing or reading the same one, is still shown.</summary>
    private async Task KeepAsync(string path, byte[] tile, CancellationToken cancel)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var part = path + ".part";
            await File.WriteAllBytesAsync(part, tile, cancel);
            File.Move(part, path, overwrite: true);
            limit.TileKept();
        }
        catch (Exception inUse) when (inUse is IOException or UnauthorizedAccessException)
        {
            // It is asked for again the next time it is on the map.
        }
    }

    /// <summary>The address in the settings can be of anything, also a page on the home network that is not for the map.</summary>
    private static bool IsImage(HttpResponseMessage response) =>
        response.Content.Headers.ContentType?.MediaType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true;

    private string Template() => string.IsNullOrWhiteSpace(tileUrl()) ? OpenStreetMap : tileUrl();

    /// <summary>Only the server: the rest of the address can have your key in it.</summary>
    private string ServerName() => Uri.TryCreate(Template(), UriKind.Absolute, out var address) ? address.Host : "unreadable address";

    private static IResult Png(byte[] bytes) => Results.Bytes(bytes, "image/png", fileDownloadName: null, enableRangeProcessing: false);
}
