using FlightGuide.Core.Services.Logging;
using FlightGuide.Loop;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.App;

public class StepLoopTests
{
    [Fact]
    public async Task An_error_is_logged_and_the_loop_goes_on()
    {
        var logLines = new ListLogWriter();
        using var stop = new CancellationTokenSource();
        var steps = 0;
        var loop = new StepLoop("The test loop", Step, new ActivityLog(new FakeClock(), logLines));

        await loop.RunAsync(stop.Token, afterAnError: TimeSpan.Zero).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(3, steps);
        Assert.Contains("The test loop failed: System.InvalidOperationException: a bug", Assert.Single(logLines.Failures));

        TimeSpan Step()
        {
            steps++;
            if (steps == 1)
            {
                throw new InvalidOperationException("a bug");
            }

            if (steps == 3)
            {
                stop.Cancel();
            }

            return TimeSpan.Zero;
        }
    }
}
