using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using FlightGuide.Downloads;

namespace FlightGuide.Builds.Publishing;

/// <summary>The release on GitHub, through GitHub's own program gh (https://cli.github.com). That one keeps the maintainer's sign-in.</summary>
internal sealed class GitHubRelease : IDataRelease
{
    private const string Tag = DataDownloads.ReleaseTag;
    private const string DigestStart = "sha256:";

    private static readonly string repository = new Uri(AppVersion.ProjectPage).AbsolutePath.Trim('/');

    public IReadOnlyList<OnlineFile>? Files()
    {
        var (exitCode, output, problem) = Run("api", $"repos/{repository}/releases/tags/{Tag}");
        if (exitCode != 0 && problem.Contains("HTTP 404", StringComparison.Ordinal))
        {
            return null;
        }

        ThrowIfFailed(exitCode, problem);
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

    public string ReadText(string name) => RunOrThrow("release", "download", Tag, "--repo", repository, "--pattern", name, "--output", "-");

    /// <summary>As a pre-release: GitHub never shows that as the newest FlightGuide.</summary>
    public void Create() => RunOrThrow(
        "release", "create", Tag, "--repo", repository, "--prerelease", "--title", "Data files",
        "--notes", "The map, Wikipedia and the borders. FlightGuide downloads these itself, on its Data page.");

    public void Upload(string path) => RunOrThrow("release", "upload", Tag, path, "--repo", repository, "--clobber");

    public void Delete(string name) => RunOrThrow("release", "delete-asset", Tag, name, "--repo", repository, "--yes");

    private static string RunOrThrow(params string[] arguments)
    {
        var (exitCode, output, problem) = Run(arguments);
        ThrowIfFailed(exitCode, problem);
        return output;
    }

    private static void ThrowIfFailed(int exitCode, string problem)
    {
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"GitHub: {problem.Trim()}");
        }
    }

    private static (int ExitCode, string Output, string Problem) Run(params string[] arguments)
    {
        var start = new ProcessStartInfo("gh", arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        start.Environment["GH_PROMPT_DISABLED"] = "1";
        try
        {
            using var gh = Process.Start(start)!;
            var problem = gh.StandardError.ReadToEndAsync();
            var output = gh.StandardOutput.ReadToEnd();
            gh.WaitForExit();
            return (gh.ExitCode, output, problem.GetAwaiter().GetResult());
        }
        catch (Win32Exception notFound)
        {
            throw new InvalidOperationException("GitHub's program gh is not installed. See the README of the update app.", notFound);
        }
    }
}
