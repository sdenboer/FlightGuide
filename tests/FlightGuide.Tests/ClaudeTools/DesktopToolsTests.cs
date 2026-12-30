using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.ClaudeTools;

public class DesktopToolsTests
{
    private sealed class FakeToolUse : IDesktopToolUse
    {
        public int Started { get; private set; }

        public int Used { get; private set; }

        public void NoteStarted() => Started++;

        public void NoteUsed() => Used++;

        public ToolUseTimes Seen() => new(null, null);
    }

    private readonly FakeTourGuide guide = new();
    private readonly FakeLookAndFind placeTools = new();
    private readonly FakeToolUse toolUse = new();
    private readonly DesktopTools tools;

    public DesktopToolsTests() => tools = new DesktopTools(guide, placeTools, toolUse);

    [Fact]
    public void The_guide_book_is_that_of_the_guide_that_is_flying()
    {
        Assert.Same(guide.Current, tools.GuideBook());
        Assert.Equal(1, toolUse.Used);
    }

    [Fact]
    public void Look_and_find_start_from_the_guide_book_of_the_guide()
    {
        tools.Look(3, 2.5);
        tools.Find("Dom");

        Assert.Equal((3, 2.5), (placeTools.Looks.Single().Clock, placeTools.Looks.Single().DistanceNm));
        Assert.Same(guide.Current, placeTools.Looks.Single().GuideBook);
        Assert.Equal(["Dom"], placeTools.Finds);
        Assert.Equal(2, toolUse.Used);
    }

    [Fact]
    public void Saying_hello_notes_that_claude_desktop_started_the_tools()
    {
        tools.ToolsStarted();

        Assert.Equal(1, toolUse.Started);
        Assert.Equal(0, toolUse.Used);
    }
}
