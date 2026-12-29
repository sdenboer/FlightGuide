using FlightGuide.Core.Services.Logging;


namespace FlightGuide.Speech;

/// <summary>A speech model on the disk. It is downloaded the first time, and only gets its real name when it is complete.</summary>
internal static class ModelFile
{
    /// <param name="what">What the log says is being downloaded.</param>
    /// <returns>The path of the model.</returns>
    public static string Ensure(string path, string what, Func<Task<Stream>> download, ActivityLog log, TimeSpan? longestSilence = null)
    {
        if (File.Exists(path))
        {
            return path;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        log.Write($"Downloading {what}…");
        var part = path + ".part";
        using (var source = download().GetAwaiter().GetResult())
        using (var target = File.Create(part))
        {
            SteadyDownload.CopyAsync(source, target, CancellationToken.None, longestSilence).GetAwaiter().GetResult();
        }

        File.Move(part, path, overwrite: true);
        return path;
    }
}
