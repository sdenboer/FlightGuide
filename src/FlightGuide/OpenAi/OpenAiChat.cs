using System.Text.Json.Nodes;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.OpenAi;

/// <summary>The GPT models, through OpenAI's Responses API. OpenAI keeps nothing (store is off), so every question has the whole conversation.</summary>
internal sealed class OpenAiChat(HttpClient client) : IChatModel
{
    private const string Api = "OpenAI";
    private const string Url = "https://api.openai.com/v1/responses";

    /// <summary>OpenAI's advice for quick answers with tools. Not "none": some models refuse that.</summary>
    private const string LittleThinking = "low";

    private const string FunctionCall = "function_call";
    private const string Completed = "completed";

    public ChatReply Ask(string apiKey, ChatRequest request, Action<string> onText)
    {
        var headers = new Dictionary<string, string> { ["Authorization"] = $"Bearer {apiKey}" };
        return Read(EventStream.Ask(client, Api, Url, headers, QuestionOf(request)), onText);
    }

    /// <summary>The most answer tokens are not sent: OpenAI counts the thinking too, which would cut answers off.</summary>
    private static JsonObject QuestionOf(ChatRequest request)
    {
        var question = new JsonObject
        {
            ["model"] = request.Model,
            ["instructions"] = request.Instructions,
            ["input"] = new JsonArray(request.Messages.SelectMany(ItemsOf).ToArray()),
            ["tools"] = new JsonArray(request.Tools.Select(ToolOf).ToArray()),
            ["reasoning"] = new JsonObject { ["effort"] = LittleThinking },
            ["store"] = false,
            ["stream"] = true,
        };
        if (!request.MayUseTools)
        {
            question["tool_choice"] = "none";
        }

        return question;
    }

    private static JsonNode ToolOf(ChatTool tool) => new JsonObject
    {
        ["type"] = "function",
        ["name"] = tool.Name,
        ["description"] = tool.Description,
        ["parameters"] = tool.Arguments.DeepClone(),
        ["strict"] = false,                                        // strict allows no optional arguments, and look has two
    };

    private static IEnumerable<JsonNode> ItemsOf(ChatMessage message) => message switch
    {
        PilotMessage pilot => [Message("user", pilot.Text)],
        GuideMessage guide => [Message("assistant", guide.Text)],
        ToolRound round => ItemsOf(round),
        _ => throw new NotSupportedException(message.GetType().Name),
    };

    private static JsonObject Message(string role, string text) => new() { ["role"] = role, ["content"] = text };

    /// <summary>Everything OpenAI gave goes back unchanged: its thinking, its text and its tool calls belong together.</summary>
    private static IEnumerable<JsonNode> ItemsOf(ToolRound round)
    {
        var given = (IReadOnlyList<JsonObject>)round.Reply.SendBack;
        var results = round.Results.Select(result => (JsonNode)new JsonObject
        {
            ["type"] = "function_call_output",
            ["call_id"] = result.Call.Id,
            ["output"] = result.Answer,
        });
        return given.Select(item => item.DeepClone()).Concat(results);
    }

    private static ChatReply Read(IEnumerable<JsonObject> events, Action<string> onText)
    {
        var items = new List<JsonObject>();
        var ended = "";
        var tokensOut = 0L;
        foreach (var data in events)
        {
            switch ((string?)data["type"])
            {
                case "response.output_text.delta" or "response.refusal.delta":
                    onText((string)data["delta"]!);
                    break;
                case "response.output_item.done":
                    items.Add(data["item"]!.DeepClone().AsObject());
                    break;
                case "response.completed" or "response.incomplete":
                    var response = data["response"]!;
                    ended = (string?)response["incomplete_details"]?["reason"] ?? Completed;
                    tokensOut = (long?)response["usage"]?["output_tokens"] ?? 0;
                    break;
                case "response.failed":
                    throw new InvalidOperationException((string?)data["response"]?["error"]?["message"]);
                case "error":
                    throw new InvalidOperationException((string?)data["message"]);
            }
        }

        // When it stopped halfway, a tool call may be half finished.
        return new ChatReply(ended == Completed ? ToolCallsIn(items) : [], ended, tokensOut, items);
    }

    private static List<ToolCall> ToolCallsIn(List<JsonObject> items) => items
        .Where(item => (string?)item["type"] == FunctionCall)
        .Select(call => new ToolCall((string)call["call_id"]!, (string)call["name"]!, JsonNode.Parse((string)call["arguments"]!)!.AsObject()))
        .ToList();
}
