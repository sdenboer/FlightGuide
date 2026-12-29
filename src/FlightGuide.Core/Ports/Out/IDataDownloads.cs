using FlightGuide.Core.Domain.Data;

namespace FlightGuide.Core.Ports.Out;

/// <summary>The finished data files that are online. Both methods throw with a plain message when it does not work.</summary>
public interface IDataDownloads
{
    IReadOnlyList<PublishedFile> Published();

    /// <summary>Downloads the file and says how it goes. Returns when it is done, which can take long. The old file stays until the new one is complete.</summary>
    void Download(DataKind kind, Action<DownloadProgress> report);
}
