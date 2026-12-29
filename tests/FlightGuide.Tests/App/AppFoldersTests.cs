
namespace FlightGuide.Tests.App;

public class AppFoldersTests
{
    private const string AppData = @"C:\Users\someone\AppData\Local";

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
    public void The_portable_version_keeps_its_data_in_AppData_wherever_it_is_unzipped()
    {
        var portable = AppFolders.Of(@"C:\games\FlightGuide\café\", isPortable: true, AppData);

        Assert.Equal(Path.Combine(AppData, "FlightGuide"), portable.Data);
        Assert.Equal(Path.Combine(AppData, "FlightGuide", "settings.json"), portable.Writable(portable.Data, "settings.json"));
        Assert.Equal(@"C:\games\FlightGuide\café\tools\FlightGuide.ClaudeTools.exe", portable.ClaudeToolsExe);
    }

    [Fact]
    public void A_data_folder_beside_the_exe_of_the_portable_version_comes_first()
    {
        var exeFolder = Directory.CreateTempSubdirectory("flightguide-portable");
        try
        {
            var data = exeFolder.CreateSubdirectory("data");

            Assert.Equal(data.FullName, AppFolders.Of(exeFolder.FullName, isPortable: true, AppData).Data);
        }
        finally
        {
            exeFolder.Delete(recursive: true);
        }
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

            var found = AppFolders.Of(published.FullName, isPortable: false, AppData);

            Assert.Equal(Path.Combine(repository.FullName, "data"), found.Data);
            Assert.Equal(Path.Combine(published.FullName, "tools", "FlightGuide.ClaudeTools.exe"), found.ClaudeToolsExe);
            Assert.Throws<DirectoryNotFoundException>(() => AppFolders.Of(parent.FullName, isPortable: false, AppData));
        }
        finally
        {
            parent.Delete(recursive: true);
        }
    }
}
