using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.In;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>The guide's look and find tools: places that are not in the guide book.</summary>
public interface ILookAndFind
{
    /// <summary>What is at a clock position and distance from the plane, or right below it (no clock).</summary>
    PlaceAnswer Look(GuideBook guideBook, int? clock, double? distanceNm);

    /// <summary>Where a named place is, within about 25 nm of the plane.</summary>
    PlaceAnswer Find(GuideBook guideBook, string name);
}
