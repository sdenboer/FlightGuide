using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.App;

public class ActivityLogTests
{
    private readonly FakeClock clock = new();
    private readonly ListLogWriter file = new();
    private readonly ActivityLog log;

    public ActivityLogTests() => log = new ActivityLog(clock, file);

    [Fact]
    public void The_same_failure_every_second_is_written_once_a_minute_with_how_often_it_happened()
    {
        for (var second = 0; second <= 60; second++)
        {
            log.Failure("Map lookup", "the disk is gone");
            clock.Advance(1);
        }

        Assert.Equal(2, file.Details.Count);
        Assert.EndsWith("Map lookup failed: the disk is gone", file.Details[0]);
        Assert.Contains("Map lookup failed in the same way, 60 time(s) since", file.Details[1]);
    }

    [Fact]
    public void An_error_from_another_place_in_the_code_with_the_same_message_is_the_same_failure()
    {
        log.Failure("Map lookup", new InvalidOperationException("the disk is gone"));
        try
        {
            throw new InvalidOperationException("the disk is gone");
        }
        catch (InvalidOperationException problem)
        {
            log.Failure("Map lookup", problem);
        }

        Assert.Single(file.Details);
    }

    [Fact]
    public void Another_failure_is_written_straight_away()
    {
        log.Failure("Map lookup", "the disk is gone");
        log.Failure("Map lookup", "the disk is full");
        log.Failure("Wikipedia lookup", "the disk is full");

        Assert.Equal(3, file.Details.Count);
    }

    [Fact]
    public void The_lines_about_the_data_can_be_read_apart()
    {
        log.Write("connected");
        log.WriteAboutData("Map: download started");

        Assert.EndsWith("Map: download started", Assert.Single(log.RecentAboutData(10)));
        Assert.Equal(2, log.Recent(10).Count);
    }

    [Fact]
    public void Detail_and_conversation_are_not_on_the_page()
    {
        log.Write("connected");
        log.Detail("detail");
        log.Conversation("words");

        Assert.EndsWith("connected", Assert.Single(log.Recent(10)));
        Assert.EndsWith("words", Assert.Single(file.Conversation));
    }

    [Fact]
    public void What_the_guide_says_without_a_voice_is_on_the_page_and_counts_as_conversation()
    {
        log.WriteConversation("Tour guide says: hello");

        Assert.Single(log.Recent(10));
        Assert.Single(file.Conversation);
        Assert.Empty(file.Lines);
    }
}
