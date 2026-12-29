using System.Net;
using System.Net.Http.Headers;
using FlightGuide.Builds;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Builds;

/// <summary>How long and how often Wikidata is asked again, without really waiting.</summary>
public class WikidataClientTests
{
    private readonly List<double> waited = [];
    private readonly List<string> said = [];
    private int asked;

    [Fact]
    public async Task An_unreachable_server_is_asked_four_times_with_longer_and_longer_pauses()
    {
        var client = ClientOf(() => throw new HttpRequestException("no internet"));

        Assert.Null(await client.AskAsync("SELECT", CancellationToken.None));

        Assert.Equal(4, asked);
        Assert.Equal([10, 20, 30], waited);
        Assert.Contains("giving up after 4 tries", said[^1]);
    }

    [Fact]
    public async Task A_busy_server_that_says_how_long_to_wait_gets_that_time()
    {
        var client = ClientOf(() =>
        {
            var busy = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            busy.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(77));
            return busy;
        });

        await client.AskAsync("SELECT", CancellationToken.None);

        Assert.Equal([77, 77, 77], waited);
    }

    [Fact]
    public async Task A_question_that_is_refused_is_not_asked_again()
    {
        var client = ClientOf(() => new HttpResponseMessage(HttpStatusCode.BadRequest));

        Assert.Null(await client.AskAsync("SELECT", CancellationToken.None));

        Assert.Equal(1, asked);
        Assert.Contains("refused the question (400)", Assert.Single(said));
    }

    private WikidataClient ClientOf(Func<HttpResponseMessage> answer)
    {
        var http = new HttpClient(new FakeHttpHandler((_, _) =>
        {
            asked++;
            return answer();
        }));
        return new WikidataClient(http, (pause, _) =>
        {
            waited.Add(pause.TotalSeconds);
            return Task.CompletedTask;
        }, said.Add);
    }
}
