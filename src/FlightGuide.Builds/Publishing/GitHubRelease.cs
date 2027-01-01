using System.Text.Json;
using FlightGuide.Downloads;

namespace FlightGuide.Builds.Publishing;

/// <summary>The release on GitHub, through GitHub's own program.</summary>
internal sealed class GitHubRelease : IDataRelease
{
    private const string Tag = DataDownloads.ReleaseTag;
    private const string DigestStart = "sha256:";

    public IReadOnlyList<OnlineFile>? Files()
    {
        var (exitCode, output, problem) = GitHubProgram.Run("api", $"repos/{GitHubProgram.Repository}/releases/tags/{Tag}");
        if (exitCode != 0 && problem.Contains("HTTP 404", StringComparison.Ordinal))
        {
            return null;
        }

        GitHubProgram.ThrowIfFailed(exitCode, problem);
        return FilesIn(output);
    }

    /// <summary>The files in GitHub's description of a release.</summary>
    public static IReadOnlyList<OnlineFile> FilesIn(string json)
    {
        using var release = JsonDocument.Parse(json);
        return [.. release.RootElement.GetProperty("assets").EnumerateArray().Select(file => new OnlineFile(
            file.GetProperty("name").GetString()!,
            file.GetProperty("size").GetInt64(),
            file.TryGetProperty("digest", out var digest) && digest.GetString() is { } text && text.StartsWith(DigestStart, StringComparison.Ordinal)
                ? text[DigestStart.Length..]
                : null))];
    }

    public string ReadText(string name) => GitHubProgram.RunOrThrow("release", "download", Tag, "--repo", GitHubProgram.Repository, "--pattern", name, "--output", "-");

    /// <summary>As a pre-release: GitHub never shows that as the newest FlightGuide.</summary>
    public void Create() => GitHubProgram.RunOrThrow(
        "release", "create", Tag, "--repo", GitHubProgram.Repository, "--prerelease", "--title", "Data files",
        "--notes", "The map, Wikipedia and the borders. FlightGuide downloads these itself, on its Data page.");

    public void Upload(string path) => GitHubProgram.RunOrThrow("release", "upload", Tag, path, "--repo", GitHubProgram.Repository, "--clobber");

    public void Delete(string name) => GitHubProgram.RunOrThrow("release", "delete-asset", Tag, name, "--repo", GitHubProgram.Repository, "--yes");
}
