using System.Net;
using FlightGuide.Claude;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Chat;

/// <summary>Claude's API when something goes wrong, with a pretend server.</summary>
public class ClaudeChatTests
{
    private const string HowToThink = """{"capabilities":{"thinking":{"types":{"disabled":{"supported":true}}}}}""";

    private static readonly ChatRequest Question = new("claude-haiku-5-5", 2000, "You are a guide.", [new PilotMessage("What's that?")], [], MayUseTools: true);

    private readonly Queue<HttpResponseMessage> answers = new();
    private readonly List<string> heard = [];
    private readonly ClaudeChat claude;

    public ClaudeChatTests() => claude = new ClaudeChat(new HttpClient(new FakeHttpHandler((_, _) => answers.Dequeue())));

    [Fact]
    public void After_a_wrong_key_the_right_one_works_without_a_restart()
    {
        Answer("""{"type":"error","error":{"type":"authentication_error","message":"invalid x-api-key"}}""", HttpStatusCode.Unauthorized);
        var problem = Assert.Throws<ChatModelException>(() => claude.Ask("wrong", Question, heard.Add));
        Assert.Equal("Claude API 401: invalid x-api-key", problem.Message);

        Answer(HowToThink);
        Answer(Lines(Streams.Text("That's the Lek.")));
        claude.Ask("right", Question, heard.Add);

        Assert.Equal(["That's the Lek."], heard);
    }

    [Fact]
    public void When_the_connection_is_lost_halfway_what_came_in_is_kept_and_the_problem_is_told()
    {
        Answer(HowToThink);
        answers.Enqueue(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(LinesAsTheyCome.ThenLost(Streams.Text("That's the Lek.|")[..3])) });

        Assert.Throws<ChatNotReachableException>(() => claude.Ask("sk-test", Question, heard.Add));

        Assert.Equal(["That's the Lek."], heard);
    }

    [Fact]
    public void A_tool_call_in_an_answer_that_never_got_its_end_is_not_run()
    {
        Answer(HowToThink);
        Answer(Lines(Streams.ToolCall("look", new { clock = 2 })[..^1]));

        var reply = claude.Ask("sk-test", Question, heard.Add);

        Assert.Empty(reply.ToolCalls);
    }

    [Fact]
    public void Two_tool_calls_in_one_answer_each_get_their_own_arguments()
    {
        Answer(HowToThink);
        Answer(Lines([.. Streams.ToolCall("look", new { clock = 2 })[..^1], .. Streams.ToolCall("find", new { name = "Lek" }, index: 1, withStart: false)]));

        var reply = claude.Ask("sk-test", Question, heard.Add);

        Assert.Equal(["look", "find"], reply.ToolCalls.Select(call => call.Name));
        Assert.Equal(2, (int)reply.ToolCalls[0].Arguments["clock"]!);
        Assert.Equal("Lek", (string?)reply.ToolCalls[1].Arguments["name"]);
    }

    private void Answer(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        answers.Enqueue(new HttpResponseMessage(status) { Content = new StringContent(body) });

    private static string Lines(IEnumerable<string> events) => string.Join('\n', events);
}
