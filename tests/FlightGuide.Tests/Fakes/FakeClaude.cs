using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using FlightGuide.Claude;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>A pretend Claude server: answers with recorded streams, one per request, and keeps what was sent.</summary>
internal sealed class FakeClaude(params IEnumerable<string>[] answers) : HttpMessageHandler
{
    private const string Models = """
        {
          "claude-haiku-5-5": { "disabled": { "supported": true }, "between_tools": { "supported": true }, "adaptive": { "supported": true } },
          "claude-sonnet-5-5": { "disabled": { "supported": false }, "between_tools": { "supported": true } },
          "claude-of-long-ago": { "disabled": { "supported": false }, "between_tools": { "supported": false } }
        }
        """;

    private readonly Queue<IEnumerable<string>> answers = new(answers);

    public List<JsonObject> Sent { get; } = [];

    public List<string> ModelsAsked { get; } = [];

    public string? ApiKey { get; private set; }

    public Dictionary<GuideAi, IChatModel> AsChatModels() => new() { [GuideAi.Claude] = new ClaudeChat(new HttpClient(this)) };

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ApiKey = request.Headers.GetValues("x-api-key").Single();
        if (request.Method == HttpMethod.Get)
        {
            var model = request.RequestUri!.Segments[^1];
            ModelsAsked.Add(model);
            var types = JsonNode.Parse(Models)![model]!.DeepClone();
            return Ok(new StringContent(new JsonObject { ["capabilities"] = new JsonObject { ["thinking"] = new JsonObject { ["types"] = types } } }.ToJsonString()));
        }

        using var body = new StreamReader(request.Content!.ReadAsStream(cancellationToken));
        Sent.Add(JsonNode.Parse(body.ReadToEnd())!.AsObject());
        return Ok(new StreamContent(new LinesAsTheyCome(answers.Dequeue())));
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    private static HttpResponseMessage Ok(HttpContent content) => new(HttpStatusCode.OK) { Content = content };
}

/// <summary>Streamed answers as Anthropic's server sends them (server-sent events).</summary>
internal static class Streams
{
    public static List<string> Events(params object[] events) => events.Select(item => "data: " + JsonSerializer.Serialize(item)).ToList();

    /// <summary>A text answer; the "|" marks where the stream cuts it into pieces.</summary>
    public static List<string> Text(string text, object? usage = null)
    {
        var events = new List<object>
        {
            new { type = "message_start", message = new { usage = usage ?? new { input_tokens = 2000, cache_read_input_tokens = 5000 } } },
            new { type = "content_block_start", index = 0, content_block = new { type = "text", text = "" } },
        };
        events.AddRange(text.Split('|').Select(part => (object)new { type = "content_block_delta", index = 0, delta = new { type = "text_delta", text = part } }));
        events.Add(new { type = "content_block_stop", index = 0 });
        events.Add(new { type = "message_delta", delta = new { stop_reason = "end_turn" }, usage = new { output_tokens = 80 } });
        return Events([.. events]);
    }

    /// <summary>A tool call (at the position <paramref name="index"/> in the answer), cut into two pieces like a real stream.</summary>
    public static List<string> ToolCall(string name, object arguments, int index = 0, bool withStart = true)
    {
        var json = JsonSerializer.Serialize(arguments);
        var events = new List<object>();
        if (withStart)
        {
            events.Add(new { type = "message_start", message = new { usage = new { input_tokens = 2000 } } });
        }

        events.Add(new { type = "content_block_start", index, content_block = new { type = "tool_use", id = "t1", name, input = new { } } });
        events.Add(new { type = "content_block_delta", index, delta = new { type = "input_json_delta", partial_json = json[..(json.Length / 2)] } });
        events.Add(new { type = "content_block_delta", index, delta = new { type = "input_json_delta", partial_json = json[(json.Length / 2)..] } });
        events.Add(new { type = "content_block_stop", index });
        events.Add(new { type = "message_delta", delta = new { stop_reason = "tool_use" }, usage = new { output_tokens = 20 } });
        return Events([.. events]);
    }

    /// <summary>The guide starts a sentence, stops halfway and calls a tool (what happened over Nieuwegein).</summary>
    public static List<string> TextThenToolCall(string text, string tool, object arguments)
    {
        var textPart = Text(text)[..^1];                                        // without its end
        return [.. textPart, .. ToolCall(tool, arguments, index: 1, withStart: false)];
    }

    public static List<string> ThinkingThenToolCall(string tool, object arguments)
    {
        var thinking = Events(
            new { type = "message_start", message = new { usage = new { input_tokens = 2000 } } },
            new { type = "content_block_start", index = 0, content_block = new { type = "thinking", thinking = "" } },
            new { type = "content_block_delta", index = 0, delta = new { type = "thinking_delta", thinking = "" } },
            new { type = "content_block_delta", index = 0, delta = new { type = "signature_delta", signature = "abc" } },
            new { type = "content_block_stop", index = 0 });
        return [.. thinking, .. ToolCall(tool, arguments, index: 1, withStart: false)];
    }
}
