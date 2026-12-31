using FlightGuide.Core.Domain.Settings;
using FlightGuide.Logging;

namespace FlightGuide.Tests.App;

public sealed class ConsoleAndFileLogTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-log");
    private readonly ConsoleAndFileLog log;
    private GuideSettings settings = new();

    public ConsoleAndFileLogTests() => log = new ConsoleAndFileLog(LogFile, () => settings, () => ["header"]);

    private string LogFile => Path.Combine(folder.FullName, "flightguide.log");

    public void Dispose() => folder.Delete(recursive: true);

    private void WriteOneOfEach()
    {
        log.Write("line");
        log.WriteDetail("detail");
        log.WriteConversation("conversation");
    }

    /// <summary>Without the date in front.</summary>
    private IEnumerable<string> InTheFile() => File.ReadAllLines(LogFile).Select(line => line[(line.IndexOf(' ') + 1)..]);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Without_debug_mode_there_is_no_file(bool debugConversation)
    {
        settings = settings with { DebugConversation = debugConversation };

        WriteOneOfEach();

        Assert.False(File.Exists(LogFile));
    }

    [Fact]
    public void A_failure_is_in_the_file_without_debug_mode_too()
    {
        log.WriteFailure("failure");
        log.Write("line");
        log.WriteFailure("another failure");

        Assert.Equal(["header", "failure", "another failure"], InTheFile());
    }

    [Fact]
    public void Debug_mode_writes_everything_but_the_conversation()
    {
        settings = settings with { DebugMode = true };

        WriteOneOfEach();

        Assert.Equal(["header", "line", "detail"], InTheFile());
    }

    [Fact]
    public void Debug_conversation_adds_the_conversation()
    {
        settings = settings with { DebugMode = true, DebugConversation = true };

        WriteOneOfEach();

        Assert.Equal(["header", "line", "detail", "conversation"], InTheFile());
    }

    [Fact]
    public void Each_time_debug_mode_is_switched_on_the_header_comes_first()
    {
        foreach (var isOn in new[] { true, false, true })
        {
            settings = settings with { DebugMode = isOn };
            log.Write("line");
        }

        Assert.Equal(["header", "line", "header", "line"], InTheFile());
    }

    [Fact]
    public void A_file_that_cannot_be_written_does_not_stop_the_guide()
    {
        settings = settings with { DebugMode = true };
        File.WriteAllText(LogFile, "");
        File.SetAttributes(LogFile, FileAttributes.ReadOnly);

        var problem = Record.Exception(() => log.Write("line"));

        File.SetAttributes(LogFile, FileAttributes.Normal);
        Assert.Null(problem);
    }

    [Fact]
    public void A_full_file_is_kept_once_as_old()
    {
        settings = settings with { DebugMode = true };
        File.WriteAllText(Path.ChangeExtension(LogFile, ".old"), "older");
        File.WriteAllText(LogFile, new string('x', 5_000_001));

        log.Write("line");

        Assert.Equal(["header", "line"], InTheFile());
        Assert.Equal(5_000_001, new FileInfo(Path.ChangeExtension(LogFile, ".old")).Length);
        Assert.Equal(2, folder.GetFiles().Length);
    }
}
