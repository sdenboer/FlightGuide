using System.Text;
using FlightGuide.Community;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Community;

/// <summary>Installing and removing the toolbar addons, in a made-up Community folder.</summary>
public sealed class ToolbarAddonsTests : IDisposable
{
    private const string PageFile = "html_ui\\page.html";

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-addons");
    private readonly string steam;
    private readonly string store;
    private bool isSimRunning;

    public ToolbarAddonsTests()
    {
        steam = MakeSim("steam");
        store = Path.Combine(folder.FullName, "store", "UserCfg.opt");
        Write(Path.Combine(Community("steam"), "someone-elses-addon", "layout.json"), "theirs");
    }

    private ToolbarAddons Addons => new(
        new CommunityFolders([steam, store], ShippedFilesOf, () => isSimRunning),
        new ActivityLog(new FakeClock(), new ListLogWriter()));

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void An_addon_is_installed_and_removed_without_touching_the_others()
    {
        Assert.Equal(ToolbarAddonState.NotInstalled, Addons.StateOf(ToolbarAddon.Map));

        Assert.Null(Addons.Install(ToolbarAddon.Map));
        Assert.Equal(ToolbarAddonState.Installed, Addons.StateOf(ToolbarAddon.Map));
        Assert.Equal(ToolbarAddonState.NotInstalled, Addons.StateOf(ToolbarAddon.Subtitles));
        Assert.Equal(["flightguide-toolbar-panel", "someone-elses-addon"], InCommunity("steam"));

        Assert.Null(Addons.Remove(ToolbarAddon.Map));
        Assert.Equal(["someone-elses-addon"], InCommunity("steam"));
        Assert.Equal("theirs", File.ReadAllText(Path.Combine(Community("steam"), "someone-elses-addon", "layout.json")));
    }

    [Theory]
    [InlineData(PageFile, "an older page")]
    [InlineData("html_ui\\gone-in-the-new-one.js", "old")]
    public void An_addon_with_other_files_is_outdated_until_it_is_updated(string file, string text)
    {
        Addons.Install(ToolbarAddon.Subtitles);
        Write(Path.Combine(Installed(ToolbarAddon.Subtitles), file), text);
        Assert.Equal(ToolbarAddonState.Outdated, Addons.StateOf(ToolbarAddon.Subtitles));

        Addons.Install(ToolbarAddon.Subtitles);

        Assert.Equal(ToolbarAddonState.Installed, Addons.StateOf(ToolbarAddon.Subtitles));
        Assert.Equal(["flightguide-toolbar-subtitles", "someone-elses-addon"], InCommunity("steam"));
    }

    [Fact]
    public void The_exe_has_every_file_of_the_built_addons()
    {
        foreach (var addon in ToolbarAddon.All)
        {
            var built = TestFiles.Source("ToolbarPanel", "Built", addon.Folder);
            var inTheExe = AddonsInTheExe.FilesOf(addon);

            Assert.Equal(
                Directory.EnumerateFiles(built, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(built, file)).Order(StringComparer.Ordinal),
                inTheExe.Keys.Order(StringComparer.Ordinal));
            Assert.All(inTheExe, file => Assert.Equal(File.ReadAllBytes(Path.Combine(built, file.Key)), file.Value));
        }
    }

    [Fact]
    public void While_the_sim_runs_it_must_start_again_after_a_change()
    {
        isSimRunning = true;

        Assert.Equal("Restart the sim", Addons.Install(ToolbarAddon.Map));
        Assert.Equal("Restart the sim", Addons.Remove(ToolbarAddon.Map));
        Assert.Equal(ToolbarAddonState.NotInstalled, Addons.StateOf(ToolbarAddon.Map));
    }

    [Fact]
    public void An_addon_that_the_sim_holds_stays_whole()
    {
        Addons.Install(ToolbarAddon.Map);
        var page = Path.Combine(Installed(ToolbarAddon.Map), PageFile);
        Write(page, "an older page");
        isSimRunning = true;

        using (File.Open(page, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Assert.Equal("Close the sim first", Addons.Install(ToolbarAddon.Map));
            Assert.Equal("Close the sim first", Addons.Remove(ToolbarAddon.Map));
        }

        Assert.Equal("an older page", File.ReadAllText(page));
        Assert.True(File.Exists(Path.Combine(Installed(ToolbarAddon.Map), "layout.json")));
        Assert.Equal(["flightguide-toolbar-panel", "someone-elses-addon"], InCommunity("steam"));
    }

    [Fact]
    public void With_two_editions_of_the_sim_both_get_it()
    {
        Addons.Install(ToolbarAddon.Map);
        MakeSim("store");
        Assert.Equal(ToolbarAddonState.Outdated, Addons.StateOf(ToolbarAddon.Map));

        Addons.Install(ToolbarAddon.Map);
        Assert.Equal(ToolbarAddonState.Installed, Addons.StateOf(ToolbarAddon.Map));
        Assert.Equal(["flightguide-toolbar-panel"], InCommunity("store"));

        Addons.Remove(ToolbarAddon.Map);
        Assert.Empty(InCommunity("store"));
        Assert.Equal(["someone-elses-addon"], InCommunity("steam"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("InstalledPackagesPath")]
    [InlineData("InstalledPackagesPath \"\"")]
    [InlineData("InstalledPackagesPath \"Packages\"")]
    [InlineData("InstalledPackagesPath \"C:\\not there\\at all\"")]
    [InlineData("InstalledPackagesPath \"C:\\never closed")]
    public void Without_a_usable_settings_file_the_sim_is_not_found(string? userCfg)
    {
        File.Delete(steam);
        if (userCfg is not null)
        {
            Write(steam, userCfg);
        }

        Assert.False(Addons.IsSimFound);
    }

    [Fact]
    public void An_addon_that_is_a_link_is_removed_but_not_what_it_points_to()
    {
        var elsewhere = Path.Combine(folder.FullName, "elsewhere");
        Write(Path.Combine(elsewhere, "layout.json"), "mine");
        MakeJunction(Installed(ToolbarAddon.Map), elsewhere);
        Assert.Equal(ToolbarAddonState.Outdated, Addons.StateOf(ToolbarAddon.Map));

        Addons.Remove(ToolbarAddon.Map);

        Assert.Equal(["someone-elses-addon"], InCommunity("steam"));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(elsewhere, "layout.json")));
    }

    [Theory]
    [InlineData("..\\beside")]
    [InlineData("someone-elses-addon\\inside")]
    [InlineData("")]
    public void A_folder_that_is_not_directly_in_community_is_refused(string name)
    {
        var addon = new ToolbarAddon("FG Odd", name, "");

        Assert.Throws<InvalidOperationException>(() => Addons.Remove(addon));
        Assert.Throws<InvalidOperationException>(() => Addons.Install(addon));
    }

    /// <summary>The settings file of a sim, like the real one, and its Community folder.</summary>
    private string MakeSim(string edition)
    {
        Directory.CreateDirectory(Community(edition));
        var userCfg = Path.Combine(folder.FullName, edition, "UserCfg.opt");
        var packages = Path.GetDirectoryName(Community(edition));
        Write(userCfg, $"Version 88\r\n{{Video\r\n\tWindowed 0\r\n}}\r\n\r\nInstalledPackagesPath \"{packages}\"\r\n");
        return userCfg;
    }

    /// <summary>A link that needs no administrator, unlike .NET's own symbolic links.</summary>
    private static void MakeJunction(string link, string target)
    {
        using var command = System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true })!;
        command.WaitForExit();
        Assert.Equal(0, command.ExitCode);
    }

    private string Community(string edition) => Path.Combine(folder.FullName, edition, "Packages", "Community");

    private string Installed(ToolbarAddon addon) => Path.Combine(Community("steam"), addon.Folder);

    private static Dictionary<string, byte[]> ShippedFilesOf(ToolbarAddon addon) => new(StringComparer.OrdinalIgnoreCase)
    {
        [PageFile] = Encoding.UTF8.GetBytes(addon.Name),
        ["layout.json"] = "{}"u8.ToArray(),
    };

    private IEnumerable<string?> InCommunity(string edition) => Directory.GetDirectories(Community(edition)).Select(Path.GetFileName).Order();

    private static void Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
}
