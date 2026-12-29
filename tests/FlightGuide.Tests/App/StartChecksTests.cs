using FlightGuide.Desktop;

namespace FlightGuide.Tests.App;

public sealed class StartChecksTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-start");
    private readonly AppFolders folders;

    public StartChecksTests() => folders = new AppFolders(folder.FullName, IsPortable: true);

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void An_exe_without_the_folders_beside_it_was_started_inside_the_zip()
    {
        var besideTheExe = Path.Combine(folder.FullName, "espeak-ng");
        var problem = Assert.Throws<CannotStartException>(() => StartChecks.IsUnzipped(besideTheExe));
        Assert.Contains("Unzip the whole folder", problem.Message);

        Directory.CreateDirectory(besideTheExe);
        StartChecks.IsUnzipped(besideTheExe);
    }

    [Fact]
    public void A_new_copy_without_a_data_folder_gets_one()
    {
        StartChecks.CanWrite(folders);

        Assert.True(Directory.Exists(folders.Data));
    }

    [Fact]
    public void A_folder_that_can_be_written_in_stays_empty()
    {
        Directory.CreateDirectory(folders.Data);

        StartChecks.CanWrite(folders);

        Assert.Empty(Directory.GetFileSystemEntries(folders.Data));
    }

    [Fact]
    public void A_folder_that_cannot_be_written_in_is_named()
    {
        Directory.CreateDirectory(Path.Combine(folders.Data, "write-check.tmp"));       // Windows refuses to make a file of it, as in a read-only folder

        var problem = Assert.Throws<CannotStartException>(() => StartChecks.CanWrite(folders));

        Assert.Contains(folder.FullName, problem.Message);
    }

    [Fact]
    public void A_second_one_is_refused_until_the_first_stops()
    {
        var name = $"FlightGuide test {Guid.NewGuid()}";
        using (StartChecks.IsTheOnlyOne(name))
        {
            var problem = Assert.Throws<CannotStartException>(() => StartChecks.IsTheOnlyOne(name));
            Assert.Contains("already running", problem.Message);
        }

        StartChecks.IsTheOnlyOne(name).Dispose();
    }

    [Fact]
    public void An_unexpected_error_is_saved_whole()
    {
        var file = Path.Combine(folder.FullName, "error.txt");

        new ProblemMessage(hasWindow: false) { ErrorFile = file }.ShowError("Oops.", "Oops. at line 1");

        Assert.Contains("Oops. at line 1", File.ReadAllText(file));
    }

    [Fact]
    public void An_error_that_cannot_be_saved_does_not_cause_another()
    {
        new ProblemMessage(hasWindow: false).ShowError("Oops.", "Oops. at line 1");
        new ProblemMessage(hasWindow: false) { ErrorFile = Path.Combine(folder.FullName, "gone", "error.txt") }.ShowError("Oops.", "Oops. at line 1");
    }
}
