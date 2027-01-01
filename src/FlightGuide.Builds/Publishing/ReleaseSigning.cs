namespace FlightGuide.Builds.Publishing;

/// <summary>What the maintainer does for signed releases: make the key once, and sign every draft before it is published.</summary>
/// <param name="askPassword">Shows the text, and gives what is typed.</param>
internal sealed class ReleaseSigning(AppFolders folders, Func<string, string> askPassword)
{
    private readonly string privateKeyPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "flightguide-release-key.pem");

    private readonly string publicKeyPath = Path.Combine(folders.Root, "src", "FlightGuide", "Updates", "release-key.pem");

    private ReleaseKey Key => new(privateKeyPath, publicKeyPath);

    public void CreateKey(Action<string> report)
    {
        var password = askPassword("Choose a password for the key: ");
        if (askPassword("The same password again: ") != password)
        {
            throw new InvalidOperationException("The passwords are not the same.");
        }

        Key.Create(password);
        report($"Private key: {privateKeyPath}. Keep a copy and the password somewhere safe, and never put it in Git.");
        report($"Public key: {publicKeyPath}. Commit this one.");
    }

    /// <summary>Takes the zip from the draft on GitHub and adds its signature there.</summary>
    /// <param name="tag">Such as "v1.1.0".</param>
    public void Sign(string? tag, Action<string> report)
    {
        if (tag is null || !Version.TryParse(tag.TrimStart('v'), out var version))
        {
            throw new InvalidOperationException("Say which release, for example: sign v1.1.0");
        }

        var folder = Directory.CreateTempSubdirectory("flightguide-sign");
        try
        {
            var zipName = $"FlightGuide-{version}.zip";
            report($"downloading {zipName}");
            GitHubProgram.RunOrThrow(
                "release", "download", $"v{version}", "--repo", GitHubProgram.Repository, "--pattern", zipName, "--dir", folder.FullName);
            var signature = Key.Sign(Path.Combine(folder.FullName, zipName), version.ToString(), askPassword("Password of the key: "));
            GitHubProgram.RunOrThrow("release", "upload", $"v{version}", signature, "--repo", GitHubProgram.Repository, "--clobber");
            report($"done: v{version} is signed. You can publish the draft.");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
