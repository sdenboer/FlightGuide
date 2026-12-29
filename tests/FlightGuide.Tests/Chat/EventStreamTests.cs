using System.Net;
using System.Text.Json.Nodes;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Chat;

public class EventStreamTests
{
    [Fact]
    public void An_answer_that_stops_halfway_does_not_keep_the_guide_waiting()
    {
        using var answer = new SilentAfter("data: 1\n"u8.ToArray());

        var lines = EventStream.Lines("Test", answer, TimeSpan.FromMilliseconds(50)).GetEnumerator();

        Assert.True(lines.MoveNext());
        Assert.Equal("data: 1", lines.Current);
        Assert.Throws<TimeoutException>(() => lines.MoveNext());
    }

    [Fact]
    public void A_connection_that_is_lost_halfway_is_told_in_the_guides_own_words()
    {
        using var answer = LinesAsTheyCome.ThenLost(["data: 1"]);

        var lines = EventStream.Lines("Test", answer, TimeSpan.FromSeconds(10)).GetEnumerator();

        Assert.True(lines.MoveNext());
        var problem = Assert.Throws<ChatNotReachableException>(() => lines.MoveNext());
        Assert.Equal("Test API not reachable: connection lost", problem.Message);
    }

    public static TheoryData<Exception> NoConnection => [new HttpRequestException("No such host is known."), new TaskCanceledException("The time limit is over.")];

    [Theory]
    [MemberData(nameof(NoConnection))]
    public void Without_a_connection_the_ai_is_not_reachable(Exception reason)
    {
        var client = new HttpClient(new FakeHttpHandler((_, _) => throw reason));

        var problem = Assert.Throws<ChatNotReachableException>(() => EventStream.Ask(client, "Test", "http://test/", new Dictionary<string, string>(), []).ToList());

        Assert.Same(reason, problem.InnerException);
    }

    [Fact]
    public void Only_the_events_of_an_answer_count()
    {
        var answer = Ask("event: ping\n: still busy\n\ndata: {\"n\":1}\ndata:{\"n\":2}\n\ndata: [DONE]\n", HttpStatusCode.OK).ToList();

        Assert.Equal([1, 2], answer.Select(data => (int)data["n"]!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("""{"error":"busy"}""")]
    [InlineData("""{"detail":"busy"}""")]
    public void A_refusal_in_a_form_we_do_not_know_still_says_what_kind_it_is(string answer)
    {
        var problem = Assert.Throws<ChatModelException>(() => Ask(answer, HttpStatusCode.ServiceUnavailable).ToList());

        Assert.Equal("Test API 503: Service Unavailable", problem.Message);
    }

    [Theory]
    [InlineData("API key not valid. Please pass a valid API key.", "API_KEY_INVALID", true)]
    [InlineData("Invalid value at 'contents'.", "BAD_VALUE", false)]
    public void Google_refuses_a_wrong_key_with_the_status_of_a_wrong_question(string message, string reason, bool isAboutTheKey)
    {
        var answer = $$$"""
            [{"error": {"code": 400, "message": "{{{message}}}", "status": "INVALID_ARGUMENT", "details": [
              {"@type": "type.googleapis.com/google.rpc.ErrorInfo", "reason": "{{{reason}}}", "domain": "googleapis.com"}]}}]
            """;

        var problem = Assert.Throws<ChatModelException>(() => Ask(answer, HttpStatusCode.BadRequest).ToList());

        Assert.Equal(isAboutTheKey, problem.IsKeyRefused);
        Assert.Equal($"Test API 400: {message}", problem.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, true)]
    [InlineData(HttpStatusCode.Forbidden, true)]
    [InlineData(HttpStatusCode.TooManyRequests, false)]
    public void The_others_refuse_a_key_with_its_own_status(HttpStatusCode status, bool isAboutTheKey)
    {
        var problem = Assert.Throws<ChatModelException>(() => Ask("""{"error": {"message": "no"}}""", status).ToList());

        Assert.Equal(isAboutTheKey, problem.IsKeyRefused);
    }

    private static IEnumerable<JsonObject> Ask(string answer, HttpStatusCode status)
    {
        var client = new HttpClient(new FakeHttpHandler((_, _) => new HttpResponseMessage(status) { Content = new StringContent(answer) }));
        return EventStream.Ask(client, "Test", "http://test/", new Dictionary<string, string>(), []);
    }
}
