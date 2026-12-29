using FlightGuide.Core.Domain.Data;

namespace FlightGuide.Core.Ports.Out;

/// <summary>What there is of the map, Wikipedia and borders data: when it was built, how big it is.</summary>
public interface IDataFiles
{
    DataFilesInfo Read();
}
