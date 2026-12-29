using FlightGuide.Core.Domain.Updates;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.App;

public class AppUpdateTests
{
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(10);

    private readonly FakeAppReleases releases = new() { Newer = () => "1.1.0" };
    private readonly AppStopper app;
    private readonly AppUpdate update;

    public AppUpdateTests()
    {
        var log = new ActivityLog(new FakeClock(), new ListLogWriter());
        app = new AppStopper(log);
        update = new AppUpdate(releases, app, log);
    }

    [Fact]
    public void A_newer_version_is_shown_and_not_installed_by_itself()
    {
        update.Check();

        Assert.Equal(new AppUpdateState("1.1.0"), update.State);
        Assert.False(app.StopRequested.IsCancellationRequested);
    }

    [Fact]
    public void Without_a_newer_version_there_is_nothing_to_start()
    {
        releases.Newer = () => null;
        update.Check();

        update.Start();

        Assert.Equal(new AppUpdateState(), update.State);
    }

    [Fact]
    public void Without_internet_there_is_no_update_and_no_error()
    {
        releases.Newer = () => throw new HttpRequestException("No internet.");

        update.Check();

        Assert.Equal(new AppUpdateState(), update.State);
    }

    [Fact]
    public void The_app_stops_when_the_new_version_is_downloaded()
    {
        update.Check();

        update.Start();

        Assert.True(app.StopRequested.WaitHandle.WaitOne(LongestWait));
        Assert.True(releases.IsInstallAsked);
    }

    [Fact]
    public void While_it_downloads_it_says_how_far_it_is_and_does_not_start_again()
    {
        using var hasReported = new ManualResetEventSlim();
        using var gate = new ManualResetEventSlim();
        var downloads = 0;
        releases.Work = report =>
        {
            downloads++;
            report(37);
            hasReported.Set();
            gate.Wait();
        };
        update.Check();

        update.Start();
        Assert.True(hasReported.Wait(LongestWait));
        update.Start();

        Assert.Equal(new AppUpdateState("1.1.0", IsRunning: true, Percent: 37), update.State);
        gate.Set();
        Assert.True(app.StopRequested.WaitHandle.WaitOne(LongestWait));
        Assert.Equal(1, downloads);
    }

    [Fact]
    public void After_a_failed_download_the_app_goes_on_and_it_can_be_tried_again()
    {
        releases.Work = _ => throw new InvalidOperationException("The disk is full.");
        update.Check();

        update.Start();

        Assert.True(SpinWait.SpinUntil(() => update.State.Error is not null, LongestWait));
        Assert.Equal(new AppUpdateState("1.1.0", Error: "The disk is full."), update.State);
        Assert.False(app.StopRequested.IsCancellationRequested);
        Assert.False(releases.IsInstallAsked);

        releases.Work = _ => { };
        update.Start();
        Assert.True(app.StopRequested.WaitHandle.WaitOne(LongestWait));
    }
}
