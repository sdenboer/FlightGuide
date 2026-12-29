using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.App;

/// <summary>
/// The data files: what there is, here and online. Downloads run in the background, one of each kind at a time, and this remembers how
/// each is going.
/// </summary>
public sealed class DataJobs(IDataDownloads downloads, IDataFiles files, IArticleTexts articles, ActivityLog log)
{
    private readonly Lock gate = new();
    private readonly Dictionary<DataKind, DataJob> jobs = [];

    /// <summary>Starts a download. False when that one is already running.</summary>
    public bool Start(DataKind kind)
    {
        lock (gate)
        {
            if (jobs.TryGetValue(kind, out var job) && job.Running)
            {
                return false;
            }

            jobs[kind] = new DataJob(Running: true, Message: "starting");
        }

        Task.Run(() => Run(kind));
        return true;
    }

    /// <summary>How each download that has been started is going.</summary>
    public IReadOnlyDictionary<DataKind, DataJob> Current()
    {
        lock (gate)
        {
            return new Dictionary<DataKind, DataJob>(jobs);
        }
    }

    public DataFilesInfo Files() => files.Read();

    /// <summary>What can be downloaded. Throws with a plain message when it cannot find out.</summary>
    public IReadOnlyList<PublishedFile> Published() => downloads.Published();

    public SavedArticles SavedArticles() => articles.AllSaved();

    /// <summary>
    /// Removes the Wikipedia texts from the disk. The guide keeps the ones of this flight in memory, so it can go on talking.
    /// Throws when a file cannot be deleted.
    /// </summary>
    public void RemoveSavedArticles()
    {
        articles.RemoveSaved();
        log.WriteAboutData("Wikipedia: the saved articles are removed");
    }

    private void Run(DataKind kind)
    {
        log.WriteAboutData($"{kind}: download started");
        try
        {
            DownloadStep? step = null;
            downloads.Download(kind, progress =>
            {
                Update(kind, job => job with { Message = progress.ToString(), Percent = progress.Percent });
                if (progress.Step != step)
                {
                    step = progress.Step;
                    log.Detail($"{kind}: {progress}");
                }
            });
            log.WriteAboutData($"{kind}: download done");
            Update(kind, job => job with { Running = false, Message = "done", Percent = null });
        }
        catch (Exception problem)
        {
            log.WriteAboutData($"{kind}: download failed: {problem.Message}");
            log.Failure($"{kind} download", problem);
            Update(kind, job => job with { Running = false, Error = problem.Message });
        }
    }

    private void Update(DataKind kind, Func<DataJob, DataJob> change)
    {
        lock (gate)
        {
            jobs[kind] = change(jobs[kind]);
        }
    }
}
