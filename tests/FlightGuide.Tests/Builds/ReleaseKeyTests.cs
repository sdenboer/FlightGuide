using FlightGuide.Builds.Publishing;
using FlightGuide.Updates;

namespace FlightGuide.Tests.Builds;

public sealed class ReleaseKeyTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-key");

    private string PrivateKey => Path.Combine(folder.FullName, "private.pem");

    private string PublicKey => Path.Combine(folder.FullName, "public.pem");

    private ReleaseKey Key => new(PrivateKey, PublicKey);

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void FlightGuide_accepts_a_zip_that_was_signed_with_the_key()
    {
        Key.Create("secret");
        var zip = Zip();

        var signature = Key.Sign(zip, "1.2.0", "secret");

        Assert.Equal(zip + ".sig", signature);
        Assert.True(ReleaseSignature.IsValid(zip, "1.2.0", File.ReadAllBytes(signature), File.ReadAllText(PublicKey)));
    }

    [Fact]
    public void The_private_key_is_locked_with_the_password()
    {
        Key.Create("secret");

        Assert.StartsWith("-----BEGIN ENCRYPTED PRIVATE KEY-----", File.ReadAllText(PrivateKey));
        Assert.DoesNotContain("PRIVATE", File.ReadAllText(PublicKey));
        Assert.Throws<InvalidOperationException>(() => Key.Sign(Zip(), "1.2.0", "wrong"));
    }

    [Fact]
    public void A_key_is_never_replaced()
    {
        Key.Create("secret");
        var before = File.ReadAllText(PrivateKey);

        Assert.Throws<InvalidOperationException>(() => Key.Create("another"));

        Assert.Equal(before, File.ReadAllText(PrivateKey));
    }

    [Fact]
    public void A_key_that_does_not_belong_to_the_one_in_flightguide_signs_nothing()
    {
        Key.Create("secret");
        new ReleaseKey(PrivateKey + "2", PublicKey + "2").Create("secret");
        File.Copy(PublicKey + "2", PublicKey, overwrite: true);

        Assert.Throws<InvalidOperationException>(() => Key.Sign(Zip(), "1.2.0", "secret"));

        Assert.Empty(folder.GetFiles("*.sig"));
    }

    private string Zip()
    {
        var path = Path.Combine(folder.FullName, "FlightGuide-1.2.0.zip");
        File.WriteAllText(path, "the program");
        return path;
    }
}
