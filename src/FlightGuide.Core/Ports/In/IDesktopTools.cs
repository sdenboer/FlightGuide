using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Ports.In;

/// <summary>What Claude Desktop's tools do: the guide book, and the look and find tools for places that are not in it.</summary>
public interface IDesktopTools
{
    /// <summary>Claude Desktop has started its tools program.</summary>
    void ToolsStarted();

    GuideBook GuideBook();

    PlaceAnswer Look(int? clock, double? distanceNm);

    PlaceAnswer Find(string name);
}
