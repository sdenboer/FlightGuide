using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Speech;

/// <summary>A speech model on the disk. It is downloaded the first time, and checked before it is used.</summary>
internal static class ModelFile
{
    /// <param name="what">What the log says is being downloaded.</param>
    /// <returns>The path of the model.</returns>
    public static string Ensure(string path, string what, CheckedFile model, CheckedDownload download, ActivityLog log)
    {
        if (IsWhole(path, model))
        {
            return path;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        log.Write($"Downloading {what}…");
        download.Save(model, path, _ => { });
        return path;
    }

    /// <summary>Looks at the size only: the checksum of a model takes seconds, and it was checked when it came in.</summary>
    private static bool IsWhole(string path, CheckedFile model) => File.Exists(path) && new FileInfo(path).Length == model.Bytes;
}
