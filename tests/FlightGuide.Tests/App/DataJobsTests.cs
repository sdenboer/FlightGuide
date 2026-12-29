using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.App;

public class DataJobsTests
{
    private readonly FakeDataDownloads downloads = new();
    private readonly ListLogWriter log = new();
    private readonly DataJobs jobs;

    public DataJobsTests()
    {
        jobs = new DataJobs(downloads, new FakeDataFiles(), new FakeArticleTexts(), new ActivityLog(new FakeClock(), log));
    }

    /// <summary>The job once it has stopped running (the download runs on its own thread).</summary>
    private DataJob Finished(DataKind kind)
    {
        var giveUpAt = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < giveUpAt)
        {
            if (jobs.Current().TryGetValue(kind, out var job) && !job.Running)
            {
                return job;
            }

            Thread.Sleep(10);
        }

        throw new TimeoutException($"The {kind} download did not finish.");
    }

    [Fact]
    public void A_download_runs_in_the_background_and_says_when_it_is_done()
    {
        downloads.Work = (_, report) => report(Unpacking(40));

        Assert.True(jobs.Start(DataKind.Wikipedia));

        var job = Finished(DataKind.Wikipedia);
        Assert.Equal("done", job.Message);
        Assert.Null(job.Percent);
        Assert.Null(job.Error);
    }

    [Fact]
    public void Each_step_of_a_download_is_in_the_detail_log_once()
    {
        downloads.Work = (_, report) =>
        {
            report(new DownloadProgress(DownloadStep.Downloading, 1_000_000, 100_000_000));
            report(Unpacking(1));
            report(Unpacking(2));
        };

        jobs.Start(DataKind.Wikipedia);

        Finished(DataKind.Wikipedia);
        Assert.Equal(["Wikipedia: downloading: 1 of 100 MB (1%)", "Wikipedia: unpacking: 1 of 100 MB (1%)"], log.Details.Select(line => line[(line.IndexOf(']') + 1)..].Trim()));
    }

    [Fact]
    public void The_same_download_cannot_start_twice_at_once()
    {
        using var gate = new ManualResetEventSlim();
        downloads.Work = (_, _) => gate.Wait();

        Assert.True(jobs.Start(DataKind.Wikipedia));
        Assert.False(jobs.Start(DataKind.Wikipedia));
        Assert.True(jobs.Current()[DataKind.Wikipedia].Running);

        gate.Set();
        Finished(DataKind.Wikipedia);
        Assert.True(jobs.Start(DataKind.Wikipedia));                    // and again once it is done
        Finished(DataKind.Wikipedia);
    }

    [Fact]
    public void A_failed_download_says_what_went_wrong()
    {
        downloads.Work = (_, _) => throw new InvalidOperationException("The disk is full.");

        jobs.Start(DataKind.Borders);

        var job = Finished(DataKind.Borders);
        Assert.Equal("The disk is full.", job.Error);
    }

    [Fact]
    public void Wikipedia_and_borders_are_downloaded_independently()
    {
        using var gate = new ManualResetEventSlim();
        downloads.Work = (kind, _) =>
        {
            if (kind == DataKind.Wikipedia)
            {
                gate.Wait();
            }
        };

        Assert.True(jobs.Start(DataKind.Wikipedia));
        Assert.True(jobs.Start(DataKind.Borders));
        Assert.False(Finished(DataKind.Borders).Running);

        gate.Set();
        Finished(DataKind.Wikipedia);
    }

    [Fact]
    public void While_it_runs_it_says_how_far_it_is()
    {
        using var hasReported = new ManualResetEventSlim();
        using var gate = new ManualResetEventSlim();
        downloads.Work = (_, report) =>
        {
            report(Unpacking(37));
            hasReported.Set();
            gate.Wait();
        };

        jobs.Start(DataKind.Map);
        hasReported.Wait();

        Assert.Equal(new DataJob(Running: true, "unpacking: 37 of 100 MB (37%)", Percent: 37), jobs.Current()[DataKind.Map]);
        gate.Set();
        Finished(DataKind.Map);
    }

    private static DownloadProgress Unpacking(int megabytes) => new(DownloadStep.Unpacking, megabytes * 1_000_000L, 100_000_000);
}
