using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using FlightGuide.Tests.Fakes;
using FlightGuide.Updates;

namespace FlightGuide.Tests.App;

public sealed class GitHubReleasesTests : IDisposable
{
    private const string ZipAddress = "https://example.org/FlightGuide.zip";

    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-update").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Theory]
    [InlineData("1.2.0", "1.2.0")]
    [InlineData("1.10.0", "1.10.0")]
    [InlineData("1.1.0", null)]
    [InlineData("1.0.9", null)]
    public void Only_a_newer_release_is_an_update(string version, string? expected)
    {
        Assert.Equal(expected, Releases(version, [], "").NewerVersion());
    }

    [Fact]
    public void The_download_is_unpacked_and_the_zip_is_gone()
    {
        var zip = ZipWithTheProgram();
        var releases = Releases("1.2.0", zip, Convert.ToHexStringLower(SHA256.HashData(zip)));
        releases.NewerVersion();

        releases.Download(_ => { });

        Assert.Equal("new", File.ReadAllText(Path.Combine(releases.NewProgram, "FlightGuide.exe")));
        Assert.Empty(Directory.GetFiles(folder));
    }

    [Fact]
    public void A_download_that_is_not_what_GitHub_has_is_refused()
    {
        var releases = Releases("1.2.0", ZipWithTheProgram(), "another checksum");
        releases.NewerVersion();

        Assert.Throws<InvalidOperationException>(() => releases.Download(_ => { }));

        Assert.False(Directory.Exists(releases.NewProgram));
        Assert.Empty(Directory.GetFiles(folder));
    }

    private GitHubReleases Releases(string version, byte[] zip, string sha256)
    {
        var release = JsonSerializer.Serialize(new
        {
            tag_name = "v" + version,
            assets = new[] { new { name = $"FlightGuide-{version}.zip", browser_download_url = ZipAddress, size = zip.Length, digest = "sha256:" + sha256 } },
        });
        var handler = new FakeHttpHandler((request, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = request.RequestUri!.AbsoluteUri == ZipAddress ? new ByteArrayContent(zip) : new StringContent(release),
        });
        return new GitHubReleases(new HttpClient(handler), "1.1.0", folder);
    }

    private static byte[] ZipWithTheProgram()
    {
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create))
        using (var file = new StreamWriter(zip.CreateEntry("FlightGuide/FlightGuide.exe").Open()))
        {
            file.Write("new");
        }

        return bytes.ToArray();
    }
}
