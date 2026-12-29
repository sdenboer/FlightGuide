using Jint;

namespace FlightGuide.Tests.Panel;

/// <summary>
/// The scripts of the toolbar panel in a JavaScript engine, with an imitation of the sim (imitation-sim.js). Time does not pass by itself,
/// so a wait of ten seconds takes no time and every run goes the same.
/// </summary>
internal sealed class PanelScripts
{
    /// <summary>The page that FlightGuide serves.</summary>
    public static string PageFolder { get; } = TestFiles.Source("FlightGuide", "Web", "panel");

    /// <summary>The part that is in the sim's Community folder.</summary>
    public static string AddOnFolder { get; } = TestFiles.Source("ToolbarPanel", "PackageSources", "html_ui", "InGamePanels", "FlightGuide");

    public static string SubtitlesPageFolder { get; } = TestFiles.Source("FlightGuide", "Web", "subtitles");

    public static string SubtitlesAddOnFolder { get; } = TestFiles.Source("ToolbarPanel", "SubtitlesSources", "html_ui", "InGamePanels", "FlightGuideSubtitles");

    private readonly Engine engine = new();

    public PanelScripts()
    {
        using var imitation = new StreamReader(typeof(PanelScripts).Assembly.GetManifestResourceStream("imitation-sim.js")!);
        engine.Execute(imitation.ReadToEnd());
        LoadFromPage("places.js");
        LoadFromPage("gps.js");
        engine.Execute(File.ReadAllText(Path.Combine(AddOnFolder, "FlightGuidePanel.js")));
        engine.Execute("const flying = {on_ground: false, speed_kt: 90}, parked = {on_ground: true, speed_kt: 0}; let outcome;");
    }

    /// <summary>Another script of the page: without a browser only the scripts that draw nothing by themselves can be loaded.</summary>
    public void LoadFromPage(string file) => engine.Execute(File.ReadAllText(Path.Combine(PageFolder, file)));

    /// <summary>Puts more around the scripts, before the steps.</summary>
    public void Execute(string script) => engine.Execute(script);

    /// <summary>Runs the steps and gives what they return, as text. A step that goes wrong gives "Error: ...".</summary>
    public string Run(string steps)
    {
        engine.Execute($"outcome = undefined; (async () => {{ {steps} }})().then(answer => {{ outcome = String(answer); }}, error => {{ outcome = String(error); }});");
        while (engine.Evaluate("outcome === undefined && timers.length > 0").AsBoolean())
        {
            engine.Execute("runNextTimer()");
        }

        var outcome = engine.Evaluate("outcome");
        Assert.False(outcome.IsUndefined(), "The steps wait for something that never comes.");
        return outcome.AsString();
    }
}
