using System.Text.Json;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Tests.Community;

/// <summary>The ready-built toolbar addons that FlightGuide ships. After a change in their sources, tools\install-panel.ps1 builds them again.</summary>
public class ShippedToolbarAddonsTests
{
    private const string Layout = "layout.json";
    private const string Manifest = "manifest.json";

    public static TheoryData<string, string> Addons => new()
    {
        { ToolbarAddon.Map.Folder, "PackageSources" },
        { ToolbarAddon.Subtitles.Folder, "SubtitlesSources" },
    };

    [Theory]
    [MemberData(nameof(Addons))]
    public void The_shipped_pages_and_icon_are_those_of_the_sources(string addon, string sources)
    {
        Assert.Equal(TextsIn(TestFiles.Source("ToolbarPanel", sources, "html_ui")), TextsIn(Path.Combine(Built(addon), "html_ui")));
    }

    /// <summary>The sim loads only the files that are in layout.json.</summary>
    [Theory]
    [InlineData("flightguide-toolbar-panel")]
    [InlineData("flightguide-toolbar-subtitles")]
    public void The_layout_has_every_file_with_its_size(string addon)
    {
        using var layout = JsonDocument.Parse(File.ReadAllText(Path.Combine(Built(addon), Layout)));
        var listed = layout.RootElement.GetProperty("content").EnumerateArray()
            .ToDictionary(file => file.GetProperty("path").GetString()!, file => file.GetProperty("size").GetInt64());

        var files = FilesIn(Built(addon)).Where(file => file is not (Layout or Manifest)).ToDictionary(file => file, file => new FileInfo(Path.Combine(Built(addon), file)).Length);

        Assert.Equal(files, listed);
        Assert.Contains($"InGamePanels/{addon}.spb", files.Keys);
    }

    private static string Built(string addon) => TestFiles.Source("ToolbarPanel", "Built", addon);

    private static Dictionary<string, string> TextsIn(string folder) =>
        FilesIn(folder).ToDictionary(file => file, file => File.ReadAllText(Path.Combine(folder, file)));

    private static IEnumerable<string> FilesIn(string folder) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'));
}
