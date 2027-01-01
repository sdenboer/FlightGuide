using System.IO.Compression;
using System.Text.Json;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Updates;

/// <summary>The releases on GitHub. Its "latest" leaves out drafts and pre-releases, so also the release with the data files.</summary>
/// <param name="current">The version of this FlightGuide, such as "1.1.0".</param>
/// <param name="updateFolder">For the download and the unpacked new version. On the same drive as the program, so the files only have to be moved.</param>
/// <param name="publicKey">Checks the signature of a release.</param>
internal sealed class GitHubReleases(HttpClient http, string current, string updateFolder, Func<string> publicKey) : IAppReleases
{
    private const string LatestRelease = "https://api.github.com/repos/sdenboer/FlightGuide/releases/latest";
    private const string FolderInTheZip = "FlightGuide";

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
        var files = release.RootElement.GetProperty("assets").EnumerateArray().ToDictionary(file => file.GetProperty("name").GetString()!);
        if (!files.TryGetValue(zipName + ReleaseSignature.FileEnding, out var signature))
        {
            return null;                                         // not signed yet, so it cannot be installed
        }

        var zip = files[zipName];
        found = new ReleaseZip(latest.ToString(), AddressOf(zip), zip.GetProperty("size").GetInt64(), AddressOf(signature));
        return found.Version;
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

        if (!ReleaseSignature.IsValid(zip, release.Version, Read(release.SignatureAddress), publicKey()))
        {
            File.Delete(zip);
            throw new InvalidOperationException("The download is damaged or was changed. Try again.");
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

    private byte[] Read(string address)
    {
        using var response = Ask(address);
        using var bytes = new MemoryStream();
        response.Content.ReadAsStream().CopyTo(bytes);
        return bytes.ToArray();
    }

    private static string AddressOf(JsonElement file) => file.GetProperty("browser_download_url").GetString()!;

    private sealed record ReleaseZip(string Version, string Address, long Bytes, string SignatureAddress);
}
