using FlightGuide.Core.Services.Logging;
using FlightGuide.Speech;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Speech;

/// <summary>The guide's voice when its model is damaged and there is no internet to get it again.</summary>
public sealed class KokoroSharpSpeechTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-voice");
    private readonly ListLogWriter logLines = new();
    private readonly FakeClock clock = new();
    private readonly HttpClient offline = new(new FakeHttpHandler((_, _) => throw new HttpRequestException("no such host")));
    private readonly KokoroSharpSpeech voice;

    public KokoroSharpSpeechTests()
    {
        File.WriteAllText(Path.Combine(folder.CreateSubdirectory("kokoro").FullName, "kokoro.onnx"), "damaged");
        voice = new KokoroSharpSpeech(new FakeSettings(), new ActivityLog(clock, logLines), clock, folder.FullName, offline);
    }

    public void Dispose()
    {
        voice.Dispose();
        offline.Dispose();
        folder.Delete(recursive: true);
    }

    [Fact]
    public void A_voice_that_could_not_start_is_tried_again()
    {
        voice.Load();
        voice.Load();

        Assert.True(voice.IsReady);
        Assert.Equal(2, logLines.Lines.Count(line => line.Contains("the voice could not start")));
    }

    [Fact]
    public void Without_a_voice_the_guide_writes_what_it_says_in_the_log()
    {
        voice.Load();

        voice.Say("Below us is [Kamerik](/kˈaːmərɪk/).");

        Assert.EndsWith("Tour guide says: Below us is Kamerik.", Assert.Single(logLines.Conversation));
        Assert.Contains("the voice could not start", voice.Problem);
        Assert.Equal(clock.Now, voice.FirstSoundAt);
        voice.ForgetFirstSound();
        Assert.Null(voice.FirstSoundAt);
    }
}
