using FlightGuide.Core.Services.Logging;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FlightGuide.Web.Pages;

/// <summary>An error in a page goes to FlightGuide's log, and the page says so instead of stopping without a word.</summary>
public sealed class PageErrors : ErrorBoundary
{
    [Inject]
    private ActivityLog Log { get; set; } = null!;

    protected override Task OnErrorAsync(Exception exception)
    {
        Log.Failure("The page", exception);
        return Task.CompletedTask;
    }
}
