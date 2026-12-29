using Microsoft.FluentUI.AspNetCore.Components;

namespace FlightGuide.Web.Pages;

/// <summary>FlightGuide's own pages, made with Blazor and Fluent (Microsoft's look).</summary>
internal static class BlazorPages
{
    public static void AddServices(IServiceCollection services)
    {
        services.AddRazorComponents().AddInteractiveServerComponents();
        services.AddFluentUIComponents(options =>
        {
            options.Toast.Position = ToastPosition.BottomEnd;
            options.DefaultStyles.FluentFieldClass = "my-1";           // the space above and below every field: my-0 (none) to my-5
        });
    }

    public static void Map(WebApplication page)
    {
        page.UseAntiforgery();
        page.MapGet("/markers/{look}/{filter}.svg", MarkerIcons.Read);
        page.MapRazorComponents<App>().AddInteractiveServerRenderMode();
    }
}
