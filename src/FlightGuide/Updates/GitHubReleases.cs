using System.Text.Json;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Updates;

/// <summary>The releases on GitHub. Its "latest" leaves out drafts and pre-releases, so also the release with the data files.</summary>
/// <param name="current">The version of this FlightGuide, such as "1.1.0".</param>
internal sealed class GitHubReleases(HttpClient http, string current) : IAppReleases
{
    private const string LatestRelease = "https://api.github.com/repos/sdenboer/FlightGuide/releases/latest";

    public string? NewerVersion()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestRelease);
        request.Headers.UserAgent.ParseAdd(AppVersion.UserAgent);
        using var response = http.Send(request);
        response.EnsureSuccessStatusCode();
        using var release = JsonDocument.Parse(response.Content.ReadAsStream());
        var latest = Version.Parse(release.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v'));
        return latest > Version.Parse(current) ? latest.ToString() : null;
    }
}
