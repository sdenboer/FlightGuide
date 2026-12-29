using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>A download that does whatever the test says.</summary>
internal sealed class FakeDataDownloads : IDataDownloads
{
    public Action<DataKind, Action<DownloadProgress>> Work { get; set; } = (_, _) => { };

    public IReadOnlyList<PublishedFile> Published() => [];

    public void Download(DataKind kind, Action<DownloadProgress> report) => Work(kind, report);
}
