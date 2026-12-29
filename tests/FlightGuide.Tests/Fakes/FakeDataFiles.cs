using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>Data files that are not there, unless a test says they are.</summary>
internal sealed class FakeDataFiles : IDataFiles
{
    private const string Built = "2026-12-28 15:35";

    public bool AreThere { get; set; }

    public DataFilesInfo Read()
    {
        var built = AreThere ? Built : null;
        return new(new MapInfo(built, [], 0), new WikipediaInfo(built, null, []), new BordersInfo(AreThere, 0, built), new DataSizes(0, 0, 0));
    }
}
