using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Tests.Fakes;
using FlightGuide.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace FlightGuide.Tests.Conversation;

/// <summary>What the subtitles window shows of what the voice says.</summary>
public class SubtitlesTests
{
    private readonly FakeClock clock = new();
    private readonly FakeVoice voice = new();
    private readonly Subtitles subtitles;

    public SubtitlesTests() => subtitles = new Subtitles(voice, clock);

    [Fact]
    public void A_silent_guide_has_no_subtitle()
    {
        Assert.Equal("", subtitles.Text());
    }

    [Fact]
    public void The_whole_sentence_stays_as_long_as_it_is_said_with_names_without_their_ipa()
    {
        voice.LatestSentence = new SpokenSentence("Below us is [Kamerik](/kˈaːmərɪk/), from 1131.", EndedAt: null);
        clock.Advance(60);

        Assert.Equal("Below us is Kamerik, from 1131.", subtitles.Text());
    }

    [Fact]
    public void The_last_sentence_stays_two_seconds()
    {
        voice.LatestSentence = new SpokenSentence("Enjoy the view.", EndedAt: clock.Now);

        clock.Advance(1.9);
        Assert.Equal("Enjoy the view.", subtitles.Text());

        clock.Advance(0.1);
        Assert.Equal("", subtitles.Text());
    }

    [Fact]
    public async Task The_window_gets_only_the_text()
    {
        voice.LatestSentence = new SpokenSentence("Enjoy the view.", EndedAt: null);
        var address = $"http://127.0.0.1:{LocalPort.Free()}";
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(address);
        await using var server = builder.Build();
        SubtitleEndpoint.Map(server, subtitles);
        await server.StartAsync();
        using var browser = new HttpClient();

        Assert.Equal("""{"text":"Enjoy the view."}""", await browser.GetStringAsync(address + "/api/subtitle"));

        voice.LatestSentence = null;
        Assert.Equal("""{"text":""}""", await browser.GetStringAsync(address + "/api/subtitle"));
    }
}
