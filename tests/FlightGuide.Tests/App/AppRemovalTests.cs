using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.App;

public class AppRemovalTests
{
    private readonly SimWithAddons sim = new();
    private readonly FakeSecretStore secrets = new() { Keys = { ["KEY"] = "secret" } };
    private readonly AppStopper app;

    public AppRemovalTests() => app = new AppStopper(Log());

    [Fact]
    public void The_windows_in_the_sim_and_the_keys_go_and_the_app_stops()
    {
        var removal = Removal();

        Assert.Null(removal.Start());

        Assert.Empty(sim.Installed);
        Assert.Equal("", secrets.Keys["KEY"]);
        Assert.True(removal.IsStarted);
        Assert.True(app.StopRequested.IsCancellationRequested);
    }

    [Fact]
    public void While_the_sim_uses_a_window_nothing_else_is_removed()
    {
        sim.IsInUse = true;
        var removal = Removal();

        Assert.Equal(ToolbarAddons.CloseTheSimFirst, removal.Start());

        Assert.Equal("secret", secrets.Keys["KEY"]);
        Assert.False(removal.IsStarted);
        Assert.False(app.StopRequested.IsCancellationRequested);
    }

    [Fact]
    public void A_FlightGuide_built_from_the_source_keeps_its_data()
    {
        var removal = Removal(isPossible: false);

        Assert.Throws<InvalidOperationException>(() => removal.Start());

        Assert.False(removal.IsStarted);
        Assert.NotEmpty(sim.Installed);
    }

    [Fact]
    public void A_folder_is_deleted_with_everything_in_it()
    {
        var folder = Directory.CreateTempSubdirectory("flightguide-removal");
        File.WriteAllText(Path.Combine(folder.CreateSubdirectory("models").FullName, "voice.bin"), "");

        Assert.True(FolderRemoval.Delete(folder.FullName));

        Assert.False(Directory.Exists(folder.FullName));
    }

    [Fact]
    public void A_folder_with_a_file_in_use_is_reported()
    {
        var folder = Directory.CreateTempSubdirectory("flightguide-removal");
        using (File.Create(Path.Combine(folder.FullName, "in-use.txt")))
        {
            Assert.False(FolderRemoval.Delete(folder.FullName, tries: 2));
        }

        Assert.True(FolderRemoval.Delete(folder.FullName));
    }

    private AppRemoval Removal(bool isPossible = true) => new(new ToolbarAddons(sim, Log()), secrets, ["KEY"], app, Log(), isPossible);

    private static ActivityLog Log() => new(new FakeClock(), new ListLogWriter());

    private sealed class SimWithAddons : ISimAddons
    {
        public HashSet<ToolbarAddon> Installed { get; } = [.. ToolbarAddon.All];

        public bool IsInUse { get; set; }

        public bool IsSimFound => true;

        public bool IsSimRunning => IsInUse;

        public ToolbarAddonState StateOf(ToolbarAddon addon) => Installed.Contains(addon) ? ToolbarAddonState.Installed : ToolbarAddonState.NotInstalled;

        public void Install(ToolbarAddon addon) => Installed.Add(addon);

        public void Remove(ToolbarAddon addon)
        {
            if (IsInUse)
            {
                throw new AddonInUseException(new IOException("In use."));
            }

            Installed.Remove(addon);
        }
    }
}
