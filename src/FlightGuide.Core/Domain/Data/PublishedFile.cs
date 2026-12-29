namespace FlightGuide.Core.Domain.Data;

/// <summary>A data file that is online: when it was built, as in <see cref="DataFilesInfo"/>, and how much there is to download.</summary>
public sealed record PublishedFile(DataKind Kind, string Built, long DownloadBytes)
{
    /// <param name="built">When the file on this PC was built. Null: not known, or there is none.</param>
    public bool IsNewerThan(string? built) => string.CompareOrdinal(Built, built) > 0;           // "2026-12-28 15:35" sorts by itself
}
