using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Updates;

/// <summary>The releases on GitHub. Its "latest" leaves out drafts and pre-releases, so also the release with the data files.</summary>
/// <param name="current">The version of this FlightGuide, such as "1.1.0".</param>
/// <param name="updateFolder">For the download and the unpacked new version. On the same drive as the program, so the files only have to be moved.</param>
internal sealed class GitHubReleases(HttpClient http, string current, string updateFolder) : IAppReleases
{
    private const string LatestRelease = "https://api.github.com/repos/sdenboer/FlightGuide/releases/latest";
    private const string FolderInTheZip = "FlightGuide";
    private const string DigestKind = "sha256:";

    private ReleaseZip? found;

    /// <summary>Whether the new version must be put in place now that FlightGuide has stopped.</summary>
    public bool IsInstallAsked { get; private set; }

    /// <summary>The program files of the downloaded version.</summary>
    public string NewProgram => Path.Combine(updateFolder, "new", FolderInTheZip);

    public string? NewerVersion()
    {
        using var response = Ask(LatestRelease);
        using var release = JsonDocument.Parse(response.Content.ReadAsStream());
        var latest = Version.Parse(release.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v'));
        if (latest <= Version.Parse(current))
        {
            return null;
        }

        var zipName = $"FlightGuide-{latest}.zip";
        var zip = release.RootElement.GetProperty("assets").EnumerateArray().First(asset => asset.GetProperty("name").GetString() == zipName);
        found = new ReleaseZip(
            zip.GetProperty("browser_download_url").GetString()!, zip.GetProperty("size").GetInt64(), zip.GetProperty("digest").GetString()!);
        return latest.ToString();
    }

    public void Download(Action<int> report)
    {
        var release = found ?? throw new InvalidOperationException("No newer version was found.");
        Directory.CreateDirectory(updateFolder);
        var zip = Path.Combine(updateFolder, "FlightGuide.zip");
        using (var response = Ask(release.Address))
        {
            DownloadedFile.SaveAsync(
                response, zip, release.Bytes / 100, bytes => report((int)(bytes * 100 / release.Bytes)), CancellationToken.None).GetAwaiter().GetResult();
        }

        if (DigestKind + Sha256Of(zip) != release.Digest)
        {
            File.Delete(zip);
            throw new InvalidOperationException("The download is damaged. Try again.");
        }

        var unpacked = Path.GetDirectoryName(NewProgram)!;
        if (Directory.Exists(unpacked))
        {
            Directory.Delete(unpacked, recursive: true);
        }

        ZipFile.ExtractToDirectory(zip, unpacked);
        File.Delete(zip);
    }

    public void InstallAfterStop() => IsInstallAsked = true;

    private HttpResponseMessage Ask(string address)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.UserAgent.ParseAdd(AppVersion.UserAgent);
        var response = http.Send(request, HttpCompletionOption.ResponseHeadersRead);
        return response.EnsureSuccessStatusCode();
    }

    private static string Sha256Of(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(file));
    }

    /// <param name="Digest">"sha256:" and the checksum GitHub made of the file.</param>
    private sealed record ReleaseZip(string Address, long Bytes, string Digest);
}
