using System.IO.Compression;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Logging;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.App;

/// <summary>The zip that "Create report" makes, from a log that FlightGuide itself wrote in debug mode.</summary>
public sealed class ProblemReportTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-report");
    private readonly FakeClock clock = new();
    private readonly FakeSettings settings = new();
    private readonly List<string> shown = [];
    private readonly ActivityLog log;
    private readonly ProblemReport report;

    public ProblemReportTests()
    {
        settings.Current = settings.Current with
        {
            PilotName = "Amelia", TileUrl = "https://tiles.example/{z}?key=secret", VoiceSpeed = 1.2, DebugMode = true, DebugConversation = true,
        };
        var logFile = Path.Combine(folder.FullName, "flightguide.log");
        log = new ActivityLog(clock, new ConsoleAndFileLog(logFile, () => settings.Current, () => ["header"]));
        report = new ProblemReport(logFile, Reports, settings, () => ["header"], clock, shown.Add);
    }

    private string Reports => Path.Combine(folder.FullName, "reports");

    public void Dispose() => folder.Delete(recursive: true);

    private string Created(string file)
    {
        report.Create();
        using var zip = ZipFile.OpenRead(shown[^1]);
        using var text = new StreamReader(zip.GetEntry(file)!.Open());
        return text.ReadToEnd().ReplaceLineEndings("\n");
    }

    [Fact]
    public void The_log_has_the_errors_and_not_what_was_said_or_where_you_are()
    {
        log.Write("connected to MSFS");
        log.Detail("notes sent: lat 45.78");
        log.Conversation("text: 'Hello.\nLook at the castle'");
        log.WriteConversation("Tour guide says: hello\nand goodbye");
        log.Failure("Map lookup", "the disk is gone\n   at SomeStep()");

        var text = Created("flightguide.log");

        Assert.Contains("connected to MSFS", text);
        Assert.Contains("Map lookup failed: the disk is gone\n   at SomeStep()", text);
        Assert.DoesNotContain("45.78", text);
        Assert.DoesNotContain("castle", text);
        Assert.DoesNotContain("goodbye", text);
    }

    [Fact]
    public void Your_name_and_that_of_the_windows_user_are_taken_out()
    {
        log.Failure("Map lookup", $@"C:\Users\{Environment.UserName}\map.sqlite of amelia is gone");

        Assert.Contains(@"C:\Users\(name)\map.sqlite of (name) is gone", Created("flightguide.log"));
    }

    [Fact]
    public void The_settings_are_those_that_are_not_the_default_without_what_is_private()
    {
        var text = Created("settings.txt");

        Assert.StartsWith("header", text);
        Assert.Contains("voiceSpeed: 1 -> 1.2", text);
        Assert.Contains("tileUrl changed", text);
        Assert.DoesNotContain("secret", text);
        Assert.DoesNotContain("Amelia", text);
    }

    [Fact]
    public void Without_a_log_there_is_still_a_report() => Assert.Empty(Created("flightguide.log"));

    [Fact]
    public void Only_the_latest_ten_are_kept()
    {
        for (var made = 0; made < 12; made++)
        {
            report.Create();
            clock.Advance(60);
        }

        Assert.Equal(shown[2..], Directory.GetFiles(Reports).Order());
    }
}
