using System.Security.Cryptography;
using System.Text;

namespace FlightGuide.Updates;

/// <summary>
/// The signature beside the zip of a release. Only the maintainer can make one, so a zip that somebody else puts on GitHub is never installed.
/// The version is signed too: an old release cannot come back as a new one.
/// </summary>
internal static class ReleaseSignature
{
    /// <summary>A release has the signature in a file with the name of its zip and this.</summary>
    public const string FileEnding = ".sig";

    private const string PublicKeyName = "FlightGuide.Updates.release-key.pem";

    /// <summary>The key that checks signatures. It is not secret, and it cannot make one.</summary>
    public static string PublicKey()
    {
        using var file = typeof(ReleaseSignature).Assembly.GetManifestResourceStream(PublicKeyName)
            ?? throw new InvalidOperationException("This FlightGuide was built without the key for updates.");
        using var text = new StreamReader(file);
        return text.ReadToEnd();
    }

    public static byte[] Make(string zip, string version, ECDsa privateKey) => privateKey.SignData(SignedText(zip, version), HashAlgorithmName.SHA256);

    public static bool IsValid(string zip, string version, byte[] signature, string publicKey)
    {
        using var key = ECDsa.Create();
        key.ImportFromPem(publicKey);
        return key.VerifyData(SignedText(zip, version), signature, HashAlgorithmName.SHA256);
    }

    private static byte[] SignedText(string zip, string version)
    {
        using var file = File.OpenRead(zip);
        return Encoding.UTF8.GetBytes($"FlightGuide {version} sha256:{Convert.ToHexStringLower(SHA256.HashData(file))}");
    }
}
