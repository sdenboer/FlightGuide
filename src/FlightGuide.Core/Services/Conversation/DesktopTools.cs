using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>Claude Desktop's tools: each one starts from the guide book of the guide that is flying.</summary>
public sealed class DesktopTools(ITourGuide guide, ILookAndFind placeTools, IDesktopToolUse toolUse) : IDesktopTools
{
    public void ToolsStarted() => toolUse.NoteStarted();

    public GuideBook GuideBook()
    {
        toolUse.NoteUsed();
        return guide.CurrentGuideBook();
    }

    public PlaceAnswer Look(int? clock, double? distanceNm)
    {
        toolUse.NoteUsed();
        return placeTools.Look(guide.CurrentGuideBook(), clock, distanceNm);
    }

    public PlaceAnswer Find(string name)
    {
        toolUse.NoteUsed();
        return placeTools.Find(guide.CurrentGuideBook(), name);
    }
}
