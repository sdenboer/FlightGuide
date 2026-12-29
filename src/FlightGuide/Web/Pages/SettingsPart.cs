using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.Settings;
using Microsoft.AspNetCore.Components;

namespace FlightGuide.Web.Pages;

/// <summary>A card of the Settings page. It shows the settings, and saves each change straight away.</summary>
public abstract class SettingsPart : ComponentBase
{
    [Inject]
    private SettingsEditor Settings { get; set; } = null!;

    [Parameter, EditorRequired]
    public PageSettings Page { get; set; } = null!;

    [Parameter, EditorRequired]
    public EventCallback<IReadOnlyList<string>> OnSaved { get; set; }

    protected GuideSettings Now => Page.Settings;

    protected Task Save(Func<GuideSettings, GuideSettings> change) => OnSaved.InvokeAsync(Settings.Save(change));

    protected Task SaveKey(string name, string key)
    {
        Settings.SaveKey(name, key);
        return OnSaved.InvokeAsync([]);
    }
}
