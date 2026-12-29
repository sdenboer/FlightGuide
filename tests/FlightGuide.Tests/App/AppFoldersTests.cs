
namespace FlightGuide.Tests.App;

public class AppFoldersTests
{
    private readonly AppFolders folders = new(Path.Combine(Path.GetTempPath(), "game", "FlightGuide"));

    [Fact]
    public void A_file_inside_the_folder_may_be_written()
    {
        var path = folders.Writable(folders.Data, "settings.json");

        Assert.Equal(Path.Combine(folders.Root, "data", "settings.json"), path);
    }

    [Fact]
    public void A_file_beside_the_folder_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => folders.Writable(Path.GetDirectoryName(folders.Root)!, "data", "my_settings.json"));
    }

    [Fact]
    public void Going_up_with_dots_does_not_get_out_of_the_folder()
    {
        Assert.Throws<InvalidOperationException>(() => folders.Writable(folders.Data, "..", "..", "data", "map.sqlite"));
    }

    [Fact]
    public void A_folder_that_only_starts_with_the_same_letters_is_outside()
    {
        Assert.Throws<InvalidOperationException>(() => folders.Writable(folders.Root + "-other", "file.txt"));
    }

    [Fact]
    public void The_portable_version_uses_the_folder_of_the_exe_whatever_it_is_called()
    {
        var portable = AppFolders.Of(@"C:\games\FlightGuide\café\", isPortable: true);

        Assert.Equal(@"C:\games\FlightGuide\café\data", portable.Data);
        Assert.Equal(@"C:\games\FlightGuide\café\tools\FlightGuide.ClaudeTools.exe", portable.ClaudeToolsExe);
    }

    [Fact]
    public void Otherwise_it_is_the_folder_with_the_solution_above_the_exe_whatever_it_is_called()
    {
        var parent = Directory.CreateTempSubdirectory("flightguide-folders");
        try
        {
            var repository = parent.CreateSubdirectory("any name");
            var published = repository.CreateSubdirectory("artifacts").CreateSubdirectory("publish");
            File.WriteAllText(Path.Combine(repository.FullName, "FlightGuide.slnx"), "");

            var found = AppFolders.Of(published.FullName, isPortable: false);

            Assert.Equal(Path.Combine(repository.FullName, "data"), found.Data);
            Assert.Equal(Path.Combine(published.FullName, "tools", "FlightGuide.ClaudeTools.exe"), found.ClaudeToolsExe);
            Assert.Throws<DirectoryNotFoundException>(() => AppFolders.Of(parent.FullName, isPortable: false));
        }
        finally
        {
            parent.Delete(recursive: true);
        }
    }
}
