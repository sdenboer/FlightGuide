using System.Diagnostics;

namespace FlightGuide;

/// <summary>What the big downloads have in common: they go to a .part file, which only gets its real name when it is complete.</summary>
internal static class DownloadedFile
{
    private static readonly TimeSpan FreshFor = TimeSpan.FromHours(20);

    public static string PartOf(string path) => path + ".part";

    /// <summary>Whether there is a copy so new that it makes no sense to ask for another.</summary>
    public static bool IsFresh(string path) => File.Exists(path) && DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < FreshFor;

    /// <summary>Saves an answer as this file, and says every so many bytes how many there are by now.</summary>
    /// <param name="have">How many bytes the .part file already has: the answer goes on from there.</param>
    /// <returns>How much came in and how fast, e.g. "900 MB in 45 s (20 MB/s)".</returns>
    public static async Task<string> SaveAsync(
        HttpResponseMessage response, string path, long reportEveryBytes, Action<long> report, CancellationToken cancel, long have = 0,
        TimeSpan? longestSilence = null)
    {
        var started = Stopwatch.StartNew();
        var cameIn = await SaveToPartAsync(response, path, reportEveryBytes, report, cancel, have, longestSilence);
        File.Move(PartOf(path), path, overwrite: true);
        var megabytes = cameIn / 1e6;
        return $"{megabytes:N0} MB in {started.Elapsed.TotalSeconds:N0} s ({megabytes / started.Elapsed.TotalSeconds:N0} MB/s)";
    }

    /// <summary>The same, but the file does not get its real name yet: for one that must be checked first.</summary>
    /// <returns>How many bytes came in.</returns>
    public static async Task<long> SaveToPartAsync(
        HttpResponseMessage response, string path, long reportEveryBytes, Action<long> report, CancellationToken cancel, long have = 0,
        TimeSpan? longestSilence = null)
    {
        var done = have;
        await using (var source = await response.Content.ReadAsStreamAsync(cancel))
        await using (var output = new FileStream(PartOf(path), have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write))
        {
            var reported = have;
            await SteadyDownload.CopyAsync(source, output, cancel, longestSilence, bytes =>
            {
                done += bytes;
                if (done - reported >= reportEveryBytes)
                {
                    reported = done;
                    report(done);
                }
            });
        }

        return done - have;
    }
}
