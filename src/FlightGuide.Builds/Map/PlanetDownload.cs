using System.Net;
using System.Net.Http.Headers;

namespace FlightGuide.Builds.Map;

/// <summary>
/// The world map file (about 95 GB) from planet.openstreetmap.org, into downloads. It goes to a .part file first and carries on
/// from there when it is started again after a stop, so a lost connection does not cost the hours before it. Every week there is a new
/// file at the same address: then it starts over, because a file made of two halves is useless. The size tells them apart.
/// </summary>
internal sealed class PlanetDownload(HttpClient http, string path, Action<string> report, string url = PlanetDownload.Address)
{
    public const string Address = "https://planet.openstreetmap.org/pbf/planet-latest.osm.pbf";
    private const long ReportEveryBytes = 200_000_000;

    /// <summary>Next to the .part file: how big the whole file is that it is a part of.</summary>
    public static string SizeFileOf(string path) => DownloadedFile.PartOf(path) + ".size";

    public async Task RunAsync(CancellationToken cancel)
    {
        var part = DownloadedFile.PartOf(path);
        if (File.Exists(part) && IsSizeOfTheWholeFile(new FileInfo(part).Length))
        {
            // It came in whole, but could not get its real name: a map was being built from the old file.
            File.Move(part, path, overwrite: true);
            File.Delete(SizeFileOf(path));
            report("world map file downloaded");
            return;
        }

        if (File.Exists(part))
        {
            using var rest = await AskAsync(from: new FileInfo(part).Length, cancel);
            if (rest.StatusCode != HttpStatusCode.RequestedRangeNotSatisfiable)      // the part is bigger than the file on the server
            {
                rest.EnsureSuccessStatusCode();                        // a server that is busy: keep the part for the next try
            }

            if (IsOfTheSameFile(rest))
            {
                await SaveAsync(rest, new FileInfo(part).Length, cancel);
                return;
            }

            report("there is a newer world map file, so the download starts over");
        }

        using var whole = await AskAsync(from: 0, cancel);
        whole.EnsureSuccessStatusCode();
        File.Delete(part);
        await File.WriteAllTextAsync(SizeFileOf(path), $"{whole.Content.Headers.ContentLength}", cancel);
        await SaveAsync(whole, have: 0, cancel);
    }

    private async Task<HttpResponseMessage> AskAsync(long from, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (from > 0)
        {
            request.Headers.Range = new RangeHeaderValue(from, null);
        }

        return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel);
    }

    private bool IsOfTheSameFile(HttpResponseMessage rest) =>
        rest.StatusCode == HttpStatusCode.PartialContent && rest.Content.Headers.ContentRange?.Length is { } size && IsSizeOfTheWholeFile(size);

    private bool IsSizeOfTheWholeFile(long size) => File.Exists(SizeFileOf(path)) && File.ReadAllText(SizeFileOf(path)) == $"{size}";

    private async Task SaveAsync(HttpResponseMessage response, long have, CancellationToken cancel)
    {
        var total = have + (response.Content.Headers.ContentLength ?? 0);
        var result = await DownloadedFile.SaveAsync(response, path, ReportEveryBytes, done => report(ProgressText(done, total)), cancel, have);
        File.Delete(SizeFileOf(path));
        report($"world map file downloaded: {result}");
    }

    private static string ProgressText(long done, long total) => total > 0
        ? $"downloading the world map file: {done / 1e9:N1} of {total / 1e9:N1} GB ({100 * done / total}%)"
        : $"downloading the world map file: {done / 1e9:N1} GB";
}
