using FlightGuide.Core.Services.Logging;
using FlightGuide.Speech;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Speech;

/// <summary>The download of a speech model, without the internet.</summary>
public sealed class ModelFileTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-model");
    private readonly ListLogWriter logLines = new();
    private int downloads;

    public void Dispose() => folder.Delete(recursive: true);

    private string Model => Path.Combine(folder.FullName, "voice", "model.bin");

    [Fact]
    public void A_model_is_downloaded_once()
    {
        Ensure(new MemoryStream("whole"u8.ToArray()));
        Ensure(new MemoryStream("again"u8.ToArray()));

        Assert.Equal(1, downloads);
        Assert.Equal("whole", File.ReadAllText(Model));
        Assert.EndsWith("Downloading the voice…", Assert.Single(logLines.Lines));
    }

    [Fact]
    public void A_download_that_falls_silent_stops_and_the_next_try_gets_the_whole_model()
    {
        Assert.Throws<TimeoutException>(() => Ensure(new SilentAfter("ha"u8.ToArray())));
        Assert.False(File.Exists(Model));

        Ensure(new MemoryStream("whole"u8.ToArray()));

        Assert.Equal("whole", File.ReadAllText(Model));
        Assert.Equal([Model], Directory.GetFiles(Path.GetDirectoryName(Model)!));
    }

    private void Ensure(Stream answer) => ModelFile.Ensure(Model, "the voice", () =>
    {
        downloads++;
        return Task.FromResult(answer);
    }, new ActivityLog(new FakeClock(), logLines), longestSilence: TimeSpan.FromMilliseconds(50));
}
