namespace FlightGuide.Core.Domain.Data;

/// <summary>The data files FlightGuide downloads.</summary>
public enum DataKind
{
    Wikipedia,
    Borders,
    Map,
}

public enum DownloadStep
{
    Downloading,
    Unpacking,
}

public sealed record DownloadProgress(DownloadStep Step, long DoneBytes, long TotalBytes)
{
    private const double BytesInMB = 1e6;

    public double Percent => 100.0 * DoneBytes / TotalBytes;

    /// <summary>"unpacking: 37 of 100 MB (37%)"</summary>
    public override string ToString() =>
        $"{Step.ToString().ToLowerInvariant()}: {DoneBytes / BytesInMB:N0} of {TotalBytes / BytesInMB:N0} MB ({Math.Floor(Percent)}%)";
}

/// <summary>How a download is going: whether it runs, the last thing it said (and how far it is, when it knows), and what went wrong.</summary>
public sealed record DataJob(bool Running, string Message, double? Percent = null, string? Error = null);
