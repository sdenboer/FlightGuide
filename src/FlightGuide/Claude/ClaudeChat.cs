using System.Text.Json.Nodes;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Claude;

/// <summary>Claude, through Anthropic's Messages API.</summary>
internal sealed class ClaudeChat(HttpClient client) : IChatModel
{
    private const string Api = "Claude";
    private const string MessagesUrl = "https://api.anthropic.com/v1/messages";
    private const string ModelsUrl = "https://api.anthropic.com/v1/models/";
    private const string ApiVersion = "2023-06-01";

    /// <summary>The ways to have no thinking up front, the best one first.</summary>
    private static readonly string[] WithoutThinking = ["disabled", "between_tools"];

    private const string ThinkingFirst = "adaptive";
    private const string ThinkingEffort = "medium";

    /// <summary>Thinking counts toward max_tokens: this much comes on top of the longest answer.</summary>
    private const int ThinkingTokens = 6000;

    private readonly Dictionary<string, JsonNode?> thinkingTypesOf = [];

    public ChatReply Ask(string apiKey, ChatRequest request, Action<string> onText)
    {
        var headers = new Dictionary<string, string> { ["x-api-key"] = apiKey, ["anthropic-version"] = ApiVersion };
        var question = QuestionOf(request);
        SetThinking(question, request, ThinkingTypesOf(request.Model, headers));

        var reply = ClaudeStream.Read(EventStream.Ask(client, Api, MessagesUrl, headers, question), onText);
        return new ChatReply(reply.ToolCalls(), reply.StopReason ?? "", reply.TokensOut, reply);
    }

    private static JsonObject QuestionOf(ChatRequest request)
    {
        var question = new JsonObject
        {
            ["model"] = request.Model,
            ["max_tokens"] = request.MostAnswerTokens,
            ["stream"] = true,
            ["tools"] = new JsonArray(request.Tools.Select(ToolOf).ToArray()),
            ["messages"] = new JsonArray(request.Messages.SelectMany(MessagesOf).ToArray()),
            ["system"] = new JsonArray(new JsonObject
            {
                ["type"] = "text",
                ["text"] = request.Instructions,
                ["cache_control"] = new JsonObject { ["type"] = "ephemeral" },
            }),
        };
        if (!request.MayUseTools)
        {
            question["tool_choice"] = new JsonObject { ["type"] = "none" };
        }

        return question;
    }

    /// <summary>
    /// Newer models think before answering unless told not to. For a guide talking out loud that only adds a pause, and the thinking
    /// counts toward max_tokens (it cut answers off after a few words). Only a guide that may think first does, when its model can.
    /// </summary>
    private static void SetThinking(JsonObject question, ChatRequest request, JsonNode? types)
    {
        if (request.MayThinkFirst && IsSupported(types, ThinkingFirst))
        {
            question["thinking"] = new JsonObject { ["type"] = ThinkingFirst };
            question["output_config"] = new JsonObject { ["effort"] = ThinkingEffort };
            question["max_tokens"] = request.MostAnswerTokens + ThinkingTokens;
        }
        else if (WithoutThinking.FirstOrDefault(type => IsSupported(types, type)) is { } thinking)
        {
            question["thinking"] = new JsonObject { ["type"] = thinking };
        }
    }

    private static bool IsSupported(JsonNode? types, string type) => (bool?)types?[type]?["supported"] == true;

    /// <summary>Which ways of thinking a model accepts differs, so Claude is asked, once per model.</summary>
    private JsonNode? ThinkingTypesOf(string model, Dictionary<string, string> headers)
    {
        if (!thinkingTypesOf.TryGetValue(model, out var types))
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, ModelsUrl + Uri.EscapeDataString(model));
            using var response = EventStream.Send(client, Api, request, headers);
            types = JsonNode.Parse(response.Content.ReadAsStream())!["capabilities"]?["thinking"]?["types"];
            thinkingTypesOf[model] = types;
        }

        return types;
    }

    private static JsonNode ToolOf(ChatTool tool) =>
        new JsonObject { ["name"] = tool.Name, ["description"] = tool.Description, ["input_schema"] = tool.Arguments.DeepClone() };

    private static IEnumerable<JsonNode> MessagesOf(ChatMessage message) => message switch
    {
        PilotMessage pilot => [Message("user", pilot.Text)],
        GuideMessage guide => [Message("assistant", guide.Text)],
        ToolRound round => [Message("assistant", WhatClaudeDid(round)), Message("user", ToolResults(round))],
        _ => throw new NotSupportedException(message.GetType().Name),
    };

    private static JsonObject Message(string role, JsonNode content) => new() { ["role"] = role, ["content"] = content };

    /// <summary>Its thinking (unchanged, signature included), what was said out loud and the tools it called.</summary>
    private static JsonArray WhatClaudeDid(ToolRound round)
    {
        var reply = (ClaudeReply)round.Reply.SendBack;
        var blocks = reply.OfType("thinking", "redacted_thinking").ToList();
        if (round.Said.Length > 0)
        {
            blocks.Add(new JsonObject { ["type"] = "text", ["text"] = round.Said });
        }

        blocks.AddRange(reply.OfType(ClaudeReply.ToolUse));
        return new JsonArray(blocks.Select(block => block.DeepClone()).ToArray());
    }

    private static JsonArray ToolResults(ToolRound round) => new(round.Results.Select(result => (JsonNode)new JsonObject
    {
        ["type"] = "tool_result",
        ["tool_use_id"] = result.Call.Id,
        ["content"] = result.Answer,
    }).ToArray());
}
