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
    private const string SignatureAddress = "https://example.org/FlightGuide.zip.sig";

    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-update").FullName;

    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public void Dispose()
    {
        key.Dispose();
        Directory.Delete(folder, recursive: true);
    }

    [Theory]
    [InlineData("1.2.0", "1.2.0")]
    [InlineData("1.10.0", "1.10.0")]
    [InlineData("1.1.0", null)]
    [InlineData("1.0.9", null)]
    public void Only_a_newer_release_is_an_update(string version, string? expected)
    {
        Assert.Equal(expected, Releases(version, [], signature: []).NewerVersion());
    }

    [Fact]
    public void A_release_that_is_not_signed_yet_is_not_an_update()
    {
        Assert.Null(Releases("1.2.0", ZipWithTheProgram(), signature: null).NewerVersion());
    }

    [Fact]
    public void The_download_is_unpacked_and_the_zip_is_gone()
    {
        var zip = ZipWithTheProgram();
        var releases = Releases("1.2.0", zip, SignatureOf(zip, "1.2.0", key));
        releases.NewerVersion();

        releases.Download(_ => { });

        Assert.Equal("new", File.ReadAllText(Path.Combine(releases.NewProgram, "FlightGuide.exe")));
        Assert.Empty(Directory.GetFiles(folder));
    }

    [Fact]
    public void A_zip_that_was_changed_is_refused()
    {
        var zip = ZipWithTheProgram();
        var signature = SignatureOf(zip, "1.2.0", key);

        AssertRefused(Releases("1.2.0", [.. zip, 0], signature));
    }

    [Fact]
    public void A_zip_signed_with_another_key_is_refused()
    {
        using var otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var zip = ZipWithTheProgram();

        AssertRefused(Releases("1.2.0", zip, SignatureOf(zip, "1.2.0", otherKey)));
    }

    [Fact]
    public void An_old_release_that_comes_back_as_a_new_one_is_refused()
    {
        var zip = ZipWithTheProgram();

        AssertRefused(Releases("1.2.0", zip, SignatureOf(zip, "1.0.0", key)));
    }

    [Fact]
    public void FlightGuide_has_the_key_that_checks_updates()
    {
        using var publicKey = ECDsa.Create();

        publicKey.ImportFromPem(ReleaseSignature.PublicKey());
    }

    private static void AssertRefused(GitHubReleases releases)
    {
        releases.NewerVersion();

        Assert.Throws<InvalidOperationException>(() => releases.Download(_ => { }));

        Assert.False(Directory.Exists(releases.NewProgram));
    }

    private byte[] SignatureOf(byte[] zip, string version, ECDsa signer)
    {
        var path = Path.Combine(folder, "signed.zip");
        File.WriteAllBytes(path, zip);
        var signature = ReleaseSignature.Make(path, version, signer);
        File.Delete(path);
        return signature;
    }

    private GitHubReleases Releases(string version, byte[] zip, byte[]? signature)
    {
        var name = $"FlightGuide-{version}.zip";
        var files = new List<object> { new { name, browser_download_url = ZipAddress, size = zip.Length } };
        if (signature is not null)
        {
            files.Add(new { name = name + ".sig", browser_download_url = SignatureAddress, size = signature.Length });
        }

        var release = JsonSerializer.Serialize(new { tag_name = "v" + version, assets = files });
        var handler = new FakeHttpHandler((request, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = request.RequestUri!.AbsoluteUri switch
            {
                ZipAddress => new ByteArrayContent(zip),
                SignatureAddress => new ByteArrayContent(signature!),
                _ => new StringContent(release),
            },
        });
        return new GitHubReleases(new HttpClient(handler), "1.1.0", folder, key.ExportSubjectPublicKeyInfoPem);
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
