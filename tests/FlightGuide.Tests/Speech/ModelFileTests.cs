using System.Security.Cryptography;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Speech;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Speech;

/// <summary>The download of a speech model, without the internet.</summary>
public sealed class ModelFileTests : IDisposable
{
    private static readonly byte[] Whole = "whole"u8.ToArray();

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-model");
    private readonly ListLogWriter logLines = new();
    private int downloads;

    public void Dispose() => folder.Delete(recursive: true);

    private string Model => Path.Combine(folder.FullName, "voice", "model.bin");

    [Fact]
    public void A_model_is_downloaded_once()
    {
        Ensure();
        Ensure();

        Assert.Equal(1, downloads);
        Assert.Equal("whole", File.ReadAllText(Model));
        Assert.EndsWith("Downloading the voice…", Assert.Single(logLines.Lines));
    }

    [Fact]
    public void A_model_that_is_not_whole_is_downloaded_again()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Model)!);
        File.WriteAllText(Model, "who");

        Ensure();

        Assert.Equal(1, downloads);
        Assert.Equal("whole", File.ReadAllText(Model));
    }

    private void Ensure()
    {
        using var http = new HttpClient(new FakeHttpHandler((_, _) =>
        {
            downloads++;
            return new HttpResponseMessage { Content = new ByteArrayContent(Whole) };
        }));
        var online = new CheckedFile("https://example.com/model.bin", Whole.Length, Convert.ToHexStringLower(SHA256.HashData(Whole)));
        ModelFile.Ensure(Model, "the voice", online, new CheckedDownload(http), new ActivityLog(new FakeClock(), logLines));
    }
}
