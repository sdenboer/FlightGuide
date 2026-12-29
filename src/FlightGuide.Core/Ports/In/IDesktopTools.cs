using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Ports.In;

/// <summary>What Claude Desktop's tools do: the notes, and the look and find tools for places that are not in them.</summary>
public interface IDesktopTools
{
    /// <summary>Claude Desktop has started its tools program.</summary>
    void ToolsStarted();

    FlightNotes Notes();

    PlaceAnswer Look(int? clock, double? distanceNm);

    PlaceAnswer Find(string name);
}
