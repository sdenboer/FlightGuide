using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace FlightGuide;

/// <summary>A big file of which the size and the checksum are known. A download that was stopped goes on where it was, and is checked when it is in.</summary>
/// <param name="longestSilence">Only a test has another one.</param>
internal sealed class CheckedDownload(HttpClient http, TimeSpan? longestSilence = null)
{
    private const long ReportEveryBytes = 10_000_000;

    /// <summary>The file only gets its name when it is complete and right. Throws an <see cref="InvalidOperationException"/> that says what to do.</summary>
    /// <param name="report">Gets how many bytes there are by now.</param>
    public void Save(CheckedFile file, string path, Action<long> report)
    {
        var unfinished = DownloadedFile.PartOf(path);
        var have = File.Exists(unfinished) ? new FileInfo(unfinished).Length : 0;
        if (have < file.Bytes)
        {
            GetRest(file.Url, path, have, report);
        }

        if (Sha256Of(unfinished) != file.Sha256)
        {
            File.Delete(unfinished);
            throw new InvalidOperationException("The download was damaged. Try again.");
        }

        File.Move(unfinished, path, overwrite: true);
    }

    private void GetRest(string url, string path, long have, Action<long> report)
    {
        try
        {
            using var response = Ask(url, have);
            response.EnsureSuccessStatusCode();
            var goesOn = response.StatusCode == HttpStatusCode.PartialContent;
            DownloadedFile.SaveToPartAsync(response, path, ReportEveryBytes, report, CancellationToken.None, goesOn ? have : 0, longestSilence)
                .GetAwaiter().GetResult();
        }
        catch (Exception problem) when (problem is HttpRequestException or HttpIOException or TimeoutException or TaskCanceledException)
        {
            throw new InvalidOperationException("The connection was lost. Try again to go on where it stopped.", problem);
        }
    }

    private HttpResponseMessage Ask(string url, long from)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (from > 0)
        {
            request.Headers.Range = new RangeHeaderValue(from, null);
        }

        return http.Send(request, HttpCompletionOption.ResponseHeadersRead);
    }

    private static string Sha256Of(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(file));
    }
}

/// <param name="Sha256">In lower case.</param>
internal sealed record CheckedFile(string Url, long Bytes, string Sha256);
