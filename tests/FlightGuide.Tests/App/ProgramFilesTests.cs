using FlightGuide.Updates;

namespace FlightGuide.Tests.App;

public sealed class ProgramFilesTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-program").FullName;
    private readonly string program;
    private readonly string newProgram;
    private readonly string oldFiles;

    public ProgramFilesTests()
    {
        program = Path.Combine(folder, "FlightGuide");
        newProgram = Path.Combine(program, "data", "update", "new");
        oldFiles = Path.Combine(program, "data", "update", "old");
        Write(program, "FlightGuide.exe", "old");
        Write(program, @"tools\tool.exe", "old");
        Write(program, @"data\settings.json", "mine");
        Write(newProgram, "FlightGuide.exe", "new");
        Write(newProgram, @"tools\tool.exe", "new");
        Write(newProgram, @"voices\another.bin", "new");
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void The_program_is_replaced_and_the_data_stays()
    {
        ProgramFiles.Replace(program, newProgram, oldFiles);

        Assert.Equal("new", Read(@"FlightGuide.exe"));
        Assert.Equal("new", Read(@"tools\tool.exe"));
        Assert.Equal("new", Read(@"voices\another.bin"));
        Assert.Equal("mine", Read(@"data\settings.json"));
    }

    [Fact]
    public void When_a_file_cannot_be_moved_everything_is_put_back()
    {
        using (File.Open(Path.Combine(program, @"tools\tool.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.ThrowsAny<IOException>(() => ProgramFiles.Replace(program, newProgram, oldFiles));
        }

        Assert.Equal("old", Read(@"FlightGuide.exe"));
        Assert.Equal("old", Read(@"tools\tool.exe"));
        Assert.False(File.Exists(Path.Combine(program, @"voices\another.bin")));
    }

    private string Read(string name) => File.ReadAllText(Path.Combine(program, name));

    private static void Write(string folder, string name, string text)
    {
        var path = Path.Combine(folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
