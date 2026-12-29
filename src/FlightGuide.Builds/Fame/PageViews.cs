using System.Globalization;
using System.IO.Compression;

namespace FlightGuide.Builds.Fame;

/// <summary>
/// QRank: the page views of a year of every Wikidata item, over all Wikimedia projects and languages (free to use, CC0). One gzipped
/// file of about 126 MB, with a line for each item: its number and its views.
/// </summary>
internal sealed class PageViews(HttpClient http, string folder, Action<string> report)
{
    public const string Address = "https://qrank.toolforge.org/download/qrank.csv.gz";
    private const long ReportEveryBytes = 50_000_000;

    /// <summary>The views of these items; an item nobody looked up is left out.</summary>
    public async Task<IReadOnlyDictionary<string, double>> OfAsync(IReadOnlySet<string> wikidataNumbers, CancellationToken cancel)
    {
        var path = Path.Combine(folder, "qrank.csv.gz");
        if (!DownloadedFile.IsFresh(path))
        {
            await DownloadAsync(path, cancel);
        }

        report("reading the page views");
        await using var file = File.OpenRead(path);
        await using var unzipped = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(unzipped);
        var views = new Dictionary<string, double>();
        while (await reader.ReadLineAsync(cancel) is { } line)
        {
            var comma = line.IndexOf(',');
            if (comma > 0 && wikidataNumbers.Contains(line[..comma])
                && double.TryParse(line.AsSpan(comma + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var count))
            {
                views[line[..comma]] = count;
            }
        }

        return views;
    }

    private async Task DownloadAsync(string path, CancellationToken cancel)
    {
        report("downloading the page views (qrank.csv.gz, about 126 MB)");
        Directory.CreateDirectory(folder);
        using var response = await http.GetAsync(Address, HttpCompletionOption.ResponseHeadersRead, cancel);
        response.EnsureSuccessStatusCode();
        var result = await DownloadedFile.SaveAsync(response, path, ReportEveryBytes, done => report($"downloading the page views: {done / 1e6:N0} MB"), cancel);
        report($"downloaded the page views: {result}");
    }
}
