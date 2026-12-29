using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;

namespace FlightGuide.Web.Pages;

/// <summary>Light, dark or the same as Windows: your choice on Settings, which the browser keeps. Always with your Windows accent colour.</summary>
internal static class ThemeChoice
{
    public const string SameAsWindows = "system";
    public const string Light = "light";
    public const string Dark = "dark";

    private const string StoredAs = "theme";
    private const string StandardBlue = "#005fb8";

    public static async Task<string> ReadAsync(IJSRuntime browser) =>
        await browser.InvokeAsync<string?>("localStorage.getItem", StoredAs) ?? SameAsWindows;

    public static ValueTask SaveAsync(IJSRuntime browser, string choice) => browser.InvokeVoidAsync("localStorage.setItem", StoredAs, choice);

    public static Task ShowAsync(IThemeService theme, string choice) => theme.SetThemeAsync(new ThemeSettings(
        Color: WindowsAccent.Read() ?? StandardBlue,
        HueTorsion: 0,
        Vibrancy: 0,
        Mode: choice switch { Light => ThemeMode.Light, Dark => ThemeMode.Dark, _ => ThemeMode.System },
        IsExact: false));
}
