using Acornima;

namespace FlightGuide.Tests.Panel;

/// <summary>The sim's browser is Chrome 49 from 2016. One newer sign in a script, and that whole script does not run.</summary>
public class PanelSyntaxTests
{
    public static TheoryData<string> Scripts() =>
        [.. Directory.GetFiles(PanelScripts.PageFolder, "*.js"), .. Directory.GetFiles(PanelScripts.AddOnFolder, "*.js"),
            .. Directory.GetFiles(PanelScripts.SubtitlesPageFolder, "*.js"), .. Directory.GetFiles(PanelScripts.SubtitlesAddOnFolder, "*.js"),
            TestFiles.Source("FlightGuide", "Web", "markers.js")];

    [Theory]
    [MemberData(nameof(Scripts))]
    public void The_browser_in_the_sim_can_read_the_script(string path)
    {
        var parser = new Parser(new ParserOptions { EcmaVersion = EcmaVersion.ES6 });

        parser.ParseScript(File.ReadAllText(path));
    }
}
