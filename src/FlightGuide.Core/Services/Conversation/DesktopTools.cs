using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>Claude Desktop's tools: each one starts from the notes of the guide that is flying.</summary>
public sealed class DesktopTools(ITourGuide guide, ILookAndFind placeTools, IDesktopToolUse toolUse) : IDesktopTools
{
    public void ToolsStarted() => toolUse.NoteStarted();

    public FlightNotes Notes()
    {
        toolUse.NoteUsed();
        return guide.CurrentNotes();
    }

    public PlaceAnswer Look(int? clock, double? distanceNm)
    {
        toolUse.NoteUsed();
        return placeTools.Look(guide.CurrentNotes(), clock, distanceNm);
    }

    public PlaceAnswer Find(string name)
    {
        toolUse.NoteUsed();
        return placeTools.Find(guide.CurrentNotes(), name);
    }
}
