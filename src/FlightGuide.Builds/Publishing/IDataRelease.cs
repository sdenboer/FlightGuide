namespace FlightGuide.Builds.Publishing;

/// <summary>The "data" release on GitHub, which FlightGuide downloads the data files from.</summary>
internal interface IDataRelease
{
    /// <summary>Null when there is no such release yet.</summary>
    IReadOnlyList<OnlineFile>? Files();

    string ReadText(string name);

    void Create();

    /// <summary>In place of a file with the same name.</summary>
    void Upload(string path);

    void Delete(string name);
}

/// <param name="Sha256">Worked out by GitHub from what came in.</param>
internal sealed record OnlineFile(string Name, long Bytes, string? Sha256);
