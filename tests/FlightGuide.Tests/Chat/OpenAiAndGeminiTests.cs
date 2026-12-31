using System.Net;
using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Gemini;
using FlightGuide.OpenAi;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Chat;

/// <summary>The guide through OpenAI and Gemini, with pretend servers: what is sent, and what is made of the answer.</summary>
public class OpenAiAndGeminiTests
{
    private readonly FakeSettings settings = new();
    private readonly FakeSecretStore secrets = new();
    private readonly FakeVoice voice = new();
    private readonly FakeLookAndFind placeTools = new();
    private readonly FakeTourGuide guide = new();
    private readonly List<HttpRequestMessage> requests = [];
    private readonly FakeHttpHandler server;
    private readonly Queue<HttpResponseMessage> answers = new();

    public OpenAiAndGeminiTests()
    {
        secrets.Keys["OPENAI_API_KEY"] = "sk-openai";
        secrets.Keys["GEMINI_API_KEY"] = "sk-gemini";
        server = new FakeHttpHandler((request, _) =>
        {
            requests.Add(request);
            return answers.Dequeue();
        });
    }

    // ----- OpenAI
    private const string OpenAiText = """
        event: response.output_text.delta
        data: {"type":"response.output_text.delta","delta":"That's the A12. It's "}

        data: {"type":"response.output_text.delta","delta":"busy."}

        data: {"type":"response.completed","response":{"status":"completed","incomplete_details":null,"usage":{"output_tokens":9}}}
        """;

    private const string OpenAiToolCall = """
        data: {"type":"response.output_item.done","item":{"id":"rs_1","type":"reasoning","summary":[],"encrypted_content":"secret"}}

        data: {"type":"response.output_item.done","item":{"id":"fc_1","type":"function_call","call_id":"call_1","name":"look","arguments":"{\"clock\":2,\"distance_nm\":1}","status":"completed"}}

        data: {"type":"response.completed","response":{"status":"completed","usage":{"output_tokens":20}}}
        """;

    [Fact]
    public void OpenAi_answers_out_loud()
    {
        Answer(OpenAiText);

        ChatThrough(GuideAi.OpenAi).Turn("What's that road?");

        Assert.Equal(["That's the A12.", "It's busy."], voice.Said);
        var sent = Sent(0);
        Assert.Equal("https://api.openai.com/v1/responses", requests[0].RequestUri!.ToString());
        Assert.Equal("Bearer sk-openai", requests[0].Headers.GetValues("Authorization").Single());
        Assert.Equal("gpt-6-luna", (string?)sent["model"]);
        Assert.False((bool)sent["store"]!);
        Assert.Contains("[What you see] comes with each message.", (string?)sent["instructions"]);
        Assert.Contains("[I say]\nWhat's that road?", (string?)sent["input"]![0]!["content"]);
        Assert.Equal("look", (string?)sent["tools"]![0]!["name"]);
        Assert.Equal("integer", (string?)sent["tools"]![0]!["parameters"]!["properties"]!["clock"]!["type"]);
    }

    [Fact]
    public void OpenAi_gets_back_its_thinking_and_its_tool_call_unchanged_with_the_tools_answer()
    {
        Answer(OpenAiToolCall);
        Answer(OpenAiText);

        ChatThrough(GuideAi.OpenAi).Turn("What's that road at my two o'clock?");

        var look = Assert.Single(placeTools.Looks);
        Assert.Equal((2, 1.0), (look.Clock, look.DistanceNm));
        var input = Sent(1)["input"]!;
        Assert.Equal(["reasoning", "function_call", "function_call_output"], Types(input).Skip(1));
        Assert.Equal("secret", (string?)input[1]!["encrypted_content"]);
        Assert.Equal("fc_1", (string?)input[2]!["id"]);
        Assert.Equal("call_1", (string?)input[3]!["call_id"]);
        Assert.Contains("A12", (string?)input[3]!["output"]);
    }

    [Fact]
    public void OpenAi_has_to_answer_after_three_tool_rounds()
    {
        for (var round = 0; round < 3; round++)
        {
            Answer(OpenAiToolCall);
        }

        Answer(OpenAiText);

        ChatThrough(GuideAi.OpenAi).Turn("What's that road?");

        Assert.Equal([null, null, null, "none"], Enumerable.Range(0, 4).Select(index => (string?)Sent(index)["tool_choice"]));
    }

    [Theory]
    [InlineData("""data: {"type":"error","code":"x","message":"Overloaded"}""")]
    [InlineData("""data: {"type":"response.failed","response":{"error":{"code":"server_error","message":"Overloaded"}}}""")]
    public void OpenAi_says_what_went_wrong_halfway(string answer)
    {
        Answer(answer);

        var problem = Assert.Throws<InvalidOperationException>(() => ChatThrough(GuideAi.OpenAi).Turn("Hi"));

        Assert.Equal("Overloaded", problem.Message);
    }

    // ----- Gemini
    private const string GeminiText = """
        event: step.start
        data: {"index":0,"step":{"type":"model_output"},"event_type":"step.start"}

        data: {"index":0,"delta":{"text":"That's the A12. It's ","type":"text"},"event_type":"step.delta"}

        data: {"index":0,"delta":{"text":"busy.","type":"text"},"event_type":"step.delta"}

        data: {"index":0,"event_type":"step.stop"}

        data: {"interaction":{"id":"","status":"completed","usage":{"total_output_tokens":9}},"event_type":"interaction.completed"}

        event: done
        data: [DONE]
        """;

    private const string GeminiToolCall = """
        data: {"index":0,"step":{"type":"thought"},"event_type":"step.start"}

        data: {"index":0,"delta":{"signature":"abc","type":"thought_signature"},"event_type":"step.delta"}

        data: {"index":0,"event_type":"step.stop"}

        data: {"index":1,"step":{"type":"function_call","id":"call_1","name":"look","arguments":{}},"event_type":"step.start"}

        data: {"index":1,"delta":{"arguments":"{\"clock\":2,","type":"arguments_delta"},"event_type":"step.delta"}

        data: {"index":1,"delta":{"arguments":"\"distance_nm\":1}","type":"arguments_delta"},"event_type":"step.delta"}

        data: {"index":1,"event_type":"step.stop"}

        data: {"interaction":{"id":"","status":"requires_action"},"event_type":"interaction.completed"}

        data: [DONE]
        """;

    [Fact]
    public void Gemini_answers_out_loud()
    {
        Answer(GeminiText);

        ChatThrough(GuideAi.Gemini).Turn("What's that road?");

        Assert.Equal(["That's the A12.", "It's busy."], voice.Said);
        var sent = Sent(0);
        Assert.Equal("https://generativelanguage.googleapis.com/v1beta/interactions", requests[0].RequestUri!.ToString());
        Assert.Equal("sk-gemini", requests[0].Headers.GetValues("x-goog-api-key").Single());
        Assert.Equal("gemini-3.5-flash-lite", (string?)sent["model"]);
        Assert.False((bool)sent["store"]!);
        Assert.Contains("[What you see] comes with each message.", (string?)sent["system_instruction"]);
        Assert.Contains("[I say]\nWhat's that road?", (string?)sent["input"]![0]!["content"]![0]!["text"]);
        Assert.Equal("look", (string?)sent["tools"]![0]!["name"]);
    }

    [Fact]
    public void Gemini_gets_back_its_thought_and_its_tool_call_whole_with_the_tools_answer()
    {
        Answer(GeminiToolCall);
        Answer(GeminiText);

        ChatThrough(GuideAi.Gemini).Turn("What's that road at my two o'clock?");

        var look = Assert.Single(placeTools.Looks);
        Assert.Equal((2, 1.0), (look.Clock, look.DistanceNm));
        var input = Sent(1)["input"]!;
        Assert.Equal(["user_input", "thought", "function_call", "function_result"], Types(input));
        Assert.Equal("abc", (string?)input[1]!["signature"]);
        Assert.Equal(2, (int)input[2]!["arguments"]!["clock"]!);
        Assert.Equal("call_1", (string?)input[3]!["call_id"]);
        Assert.Contains("A12", (string?)input[3]!["result"]![0]!["text"]);
    }

    [Fact]
    public void Gemini_has_to_answer_after_three_tool_rounds()
    {
        for (var round = 0; round < 3; round++)
        {
            Answer(GeminiToolCall);
        }

        Answer(GeminiText);

        ChatThrough(GuideAi.Gemini).Turn("What's that road?");

        Assert.Equal([null, null, null, "none"], Enumerable.Range(0, 4).Select(index => (string?)Sent(index)["generation_config"]?["tool_choice"]));
    }

    [Fact]
    public void Gemini_says_what_went_wrong_halfway()
    {
        Answer("""data: {"event_type":"error","error":{"code":"x","message":"Overloaded"}}""");

        var problem = Assert.Throws<InvalidOperationException>(() => ChatThrough(GuideAi.Gemini).Turn("Hi"));

        Assert.Equal("Overloaded", problem.Message);
    }

    // ----- both
    [Theory]
    [InlineData("openai", """{"error":{"message":"Quota used up"}}""", "OpenAI API 429: Quota used up")]
    [InlineData("gemini", """[{"error":{"code":429,"message":"Quota used up"}}]""", "Gemini API 429: Quota used up")]
    [InlineData("gemini", "<html>", "Gemini API 429: Too Many Requests")]
    public void A_refusal_says_what_the_company_says(string mode, string answer, string expected)
    {
        answers.Enqueue(new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent(answer) });

        var problem = Assert.Throws<ChatModelException>(() => ChatThrough(GuideAi.All.Single(ai => ai.Mode == mode)).Turn("Hi"));

        Assert.Equal(expected, problem.Message);
    }

    [Fact]
    public void The_conversation_goes_on_with_another_ai()
    {
        Answer(OpenAiText);
        Answer(GeminiText);
        var chat = ChatThrough(GuideAi.OpenAi);
        chat.Turn("What's that road?");

        settings.Current = settings.Current with { GuideMode = GuideAi.Gemini.Mode };
        chat.Turn("Where does it go?");

        var input = Sent(1)["input"]!;
        Assert.Equal(["user_input", "model_output", "user_input"], Types(input));
        Assert.Equal("That's the A12. It's busy.", (string?)input[1]!["content"]![0]!["text"]);
    }

    private ChatTurn ChatThrough(GuideAi ai)
    {
        settings.Current = settings.Current with { GuideMode = ai.Mode };
        var client = new HttpClient(server);
        var chatModels = new Dictionary<GuideAi, IChatModel> { [GuideAi.OpenAi] = new OpenAiChat(client), [GuideAi.Gemini] = new GeminiChat(client) };
        var toolbox = new ApiTools(placeTools, new NoSearch(), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        var clock = new FakeClock();
        return new ChatTurn(chatModels, secrets, toolbox, guide, voice, settings, new FakeInstructions(), new ActivityLog(clock, new ListLogWriter()), clock);
    }

    private void Answer(string events) => answers.Enqueue(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(events) });

    private JsonObject Sent(int index) => JsonNode.Parse(server.Bodies[index])!.AsObject();

    private static List<string?> Types(JsonNode items) => [.. items.AsArray().Select(item => (string?)item!["type"])];
}
