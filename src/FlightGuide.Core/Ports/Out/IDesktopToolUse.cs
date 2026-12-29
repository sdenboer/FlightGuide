namespace FlightGuide.Core.Ports.Out;

/// <summary>When Claude Desktop last started and last used the tools, so "Ready to fly?" can tell whether they are set up.</summary>
public interface IDesktopToolUse
{
    void NoteStarted();

    void NoteUsed();

    ToolUseTimes Seen();
}
