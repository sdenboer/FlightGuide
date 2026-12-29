using Microsoft.AspNetCore.Components;

namespace FlightGuide.Web.Pages;

/// <summary>A part of a page that changes by itself: it reads again every few seconds.</summary>
public abstract class LivePage : ComponentBase, IDisposable
{
    private readonly PeriodicTimer timer = new(TimeSpan.FromSeconds(1));

    /// <summary>For what takes some time to read.</summary>
    protected virtual TimeSpan ReadEvery => TimeSpan.FromSeconds(1);

    protected abstract Task ReadAsync();

    protected override Task OnInitializedAsync() => ReadAsync();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        timer.Period = ReadEvery;
        while (await timer.WaitForNextTickAsync())
        {
            await ReadAsync();
            StateHasChanged();
        }
    }

    public void Dispose()
    {
        timer.Dispose();
        GC.SuppressFinalize(this);
    }
}
