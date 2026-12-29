namespace FlightGuide.Tests.App;

public class FolderRemovalTests
{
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
}
