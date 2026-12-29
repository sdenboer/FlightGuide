using System.Globalization;
using System.Text.Json;

namespace FlightGuide.Builds.Wikipedia;

/// <summary>
/// Wikipedia's public database dumps. A dump is only downloaded again when Wikimedia has a newer one (they come about twice a
/// month), and not even asked about when the copy is under 20 hours old.
/// </summary>
internal sealed class DumpDownloads(HttpClient http, string folder, Action<string> report)
{
    private const string SeenFile = "wiki-dumps.json";
    private const long ReportEveryBytes = 100_000_000;
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private string SeenPath => Path.Combine(folder, SeenFile);

    /// <summary>The path of the newest copy of one dump of one language's Wikipedia, downloading it if needed.</summary>
    public async Task<string> EnsureAsync(string language, string dump, CancellationToken cancel)
    {
        var name = $"{language}wiki-latest-{dump}.sql.gz";
        var url = $"https://dumps.wikimedia.org/{language}wiki/latest/{name}";
        var path = Path.Combine(folder, name);
        if (DownloadedFile.IsFresh(path))
        {
            return path;
        }

        if (File.Exists(path))
        {
            var newest = await DateOfAsync(url, cancel);
            if (newest is null || newest == ReadSeen().GetValueOrDefault(name))
            {
                return path;
            }
        }

        return await DownloadAsync(url, name, path, cancel);
    }

    private async Task<string> DownloadAsync(string url, string name, string path, CancellationToken cancel)
    {
        using var response = await http.SendAsync(new HttpRequestMessage(HttpMethod.Get, url), HttpCompletionOption.ResponseHeadersRead, cancel);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength ?? 0;
        var result = await DownloadedFile.SaveAsync(
            response, path, ReportEveryBytes, done => report($"downloading {name}: {done / 1e6:N0} of {total / 1e6:N0} MB"), cancel);
        report($"downloaded {name}: {result}");
        var seen = ReadSeen();
        seen[name] = DateText(response.Content.Headers.LastModified) ?? "";
        File.WriteAllText(SeenPath, JsonSerializer.Serialize(seen, Indented));
        return path;
    }

    /// <summary>Wikimedia's date for a dump, or null when Wikimedia cannot be reached.</summary>
    private async Task<string?> DateOfAsync(string url, CancellationToken cancel)
    {
        try
        {
            using var response = await http.SendAsync(new HttpRequestMessage(HttpMethod.Head, url), cancel);
            return DateText(response.Content.Headers.LastModified);
        }
        catch (Exception problem) when (problem is HttpRequestException || (problem is TaskCanceledException && !cancel.IsCancellationRequested))
        {
            return null;
        }
    }

    private static string? DateText(DateTimeOffset? date) => date?.ToUniversalTime().ToString("R", CultureInfo.InvariantCulture);

    /// <summary>Dump name to Wikimedia's date for the copy we have.</summary>
    private Dictionary<string, string> ReadSeen()
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(SeenPath)) ?? [];
        }
        catch (Exception problem) when (problem is IOException or JsonException)
        {
            return [];
        }
    }
}
