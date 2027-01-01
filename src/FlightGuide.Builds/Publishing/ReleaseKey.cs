using System.Security.Cryptography;
using FlightGuide.Updates;

namespace FlightGuide.Builds.Publishing;

/// <summary>
/// The two keys of the releases. The private one signs: it is outside the repository and locked with a password. The public one checks, and is
/// built into FlightGuide.
/// </summary>
internal sealed class ReleaseKey(string privateKeyPath, string publicKeyPath)
{
    private static readonly PbeParameters locked = new(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, iterationCount: 600_000);

    /// <summary>Never in place of a key that is there: without that one, FlightGuides that people have cannot be updated.</summary>
    public void Create(string password)
    {
        if (File.Exists(privateKeyPath) || File.Exists(publicKeyPath))
        {
            throw new InvalidOperationException($"There is a key already: {privateKeyPath} and {publicKeyPath}");
        }

        if (password.Length == 0)
        {
            throw new InvalidOperationException("The key needs a password.");
        }

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        File.WriteAllText(privateKeyPath, key.ExportEncryptedPkcs8PrivateKeyPem(password, locked));
        File.WriteAllText(publicKeyPath, key.ExportSubjectPublicKeyInfoPem());
    }

    /// <summary>Puts the signature beside the zip, and checks it the way FlightGuide does.</summary>
    /// <returns>Where the signature is.</returns>
    public string Sign(string zip, string version, string password)
    {
        using var key = ECDsa.Create();
        try
        {
            key.ImportFromEncryptedPem(File.ReadAllText(privateKeyPath), password);
        }
        catch (CryptographicException wrongPassword)
        {
            throw new InvalidOperationException("The key does not open with this password.", wrongPassword);
        }

        var signature = ReleaseSignature.Make(zip, version, key);
        if (!ReleaseSignature.IsValid(zip, version, signature, File.ReadAllText(publicKeyPath)))
        {
            throw new InvalidOperationException($"{privateKeyPath} does not belong to the key in FlightGuide.");
        }

        var path = zip + ReleaseSignature.FileEnding;
        File.WriteAllBytes(path, signature);
        return path;
    }
}
