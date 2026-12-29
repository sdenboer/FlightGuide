using FlightGuide.Core.Domain.Updates;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.App;

/// <summary>Finds a newer FlightGuide, and replaces this one with it when the pilot asks for that.</summary>
public sealed class AppUpdate(IAppReleases releases, AppStopper app, ActivityLog log)
{
    private readonly Lock gate = new();
    private AppUpdateState state = new();

    public AppUpdateState State
    {
        get
        {
            lock (gate)
            {
                return state;
            }
        }
    }

    /// <summary>Looks online. Without internet there is just no update to show.</summary>
    public void Check()
    {
        try
        {
            if (releases.NewerVersion() is not { } version)
            {
                return;
            }

            log.Write($"FlightGuide {version} is available");
            Change(now => now with { NewVersion = version });
        }
        catch (Exception problem)
        {
            log.Failure("Looking for a new version", problem);
        }
    }

    /// <summary>Downloads the new version in the background, and then stops FlightGuide so that it can be replaced. Does nothing while that is already going on.</summary>
    public void Start()
    {
        lock (gate)
        {
            if (state.NewVersion is null || state.IsRunning)
            {
                return;
            }

            state = state with { IsRunning = true, Percent = 0, Error = null };
        }

        Task.Run(Run);
    }

    private void Run()
    {
        try
        {
            log.Write($"FlightGuide {State.NewVersion}: download started");
            releases.Download(percent => Change(now => now with { Percent = percent }));
            releases.InstallAfterStop();
            app.Stop();
        }
        catch (Exception problem)
        {
            log.Write($"The update failed: {problem.Message}");
            log.Failure("The update", problem);
            Change(now => now with { IsRunning = false, Error = problem.Message });
        }
    }

    private void Change(Func<AppUpdateState, AppUpdateState> change)
    {
        lock (gate)
        {
            state = change(state);
        }
    }
}
