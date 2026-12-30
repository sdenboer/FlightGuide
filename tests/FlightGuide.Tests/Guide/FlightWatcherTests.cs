using FlightGuide.Core.Services.Guide;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Guide;

public class FlightWatcherTests
{
    private readonly FakeFlightSource source = new();
    private readonly ListLogWriter logLines = new();
    private readonly TestGuide test = new();
    private readonly FlightWatcher watcher;
    private readonly TourGuide guide;

    public FlightWatcherTests()
    {
        guide = new TourGuide(test.Clock, test.Settings, test.Settings, test.Places, test.Regions, TestGuide.Rules, TestGuide.Languages, test.Heard);
        watcher = new FlightWatcher(source, guide, new ActivityLog(test.Clock, logLines), test.Clock);
    }

    [Fact]
    public void A_sim_that_is_not_running_is_in_the_guide_book_and_logged_once()
    {
        Assert.False(watcher.Tick());
        Assert.False(watcher.Tick());

        Assert.Equal("sim not running", guide.CurrentGuideBook().Status);
        Assert.Single(logLines.Lines);
        Assert.Contains("waiting for MSFS (MSFS is not running)", logLines.Lines[0]);
    }

    [Fact]
    public void A_sim_that_starts_is_connected_and_logged_once()
    {
        watcher.Tick();
        source.Sample = TestGuide.Sample(TestGuide.Start, track: 0.0, speedKnots: 100.0);

        Assert.True(watcher.Tick());
        Assert.True(watcher.Tick());

        Assert.Equal("ok", guide.CurrentGuideBook().Status);
        Assert.Equal(2, logLines.Lines.Count);
        Assert.Contains("connected to MSFS", logLines.Lines[1]);
    }

    [Fact]
    public void The_position_is_in_the_detail_log_once_a_minute()
    {
        source.Sample = TestGuide.Sample(TestGuide.Start, track: 0.0, speedKnots: 100.0);
        for (var second = 0; second <= 60; second++)
        {
            watcher.Tick();
            test.Clock.Advance(1);
        }

        Assert.Equal(2, logLines.Details.Count);
        Assert.Contains("plane at 37.0000, -113.0000, 6000 ft (1000 above the ground), 100 kt, heading 0, track 0", logLines.Details[0]);
    }

    [Fact]
    public void A_sim_that_is_closed_is_waited_for_again()
    {
        source.Sample = TestGuide.Sample(TestGuide.Start, track: 0.0, speedKnots: 100.0);
        watcher.Tick();

        source.Sample = null;

        Assert.False(watcher.Tick());
        Assert.Equal("sim not running", guide.CurrentGuideBook().Status);
    }
}
