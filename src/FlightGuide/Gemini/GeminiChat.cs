using System.Text.Json.Nodes;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Gemini;

/// <summary>Gemini, through Google's Interactions API. Google keeps nothing (store is off), so every question has the whole conversation.</summary>
internal sealed class GeminiChat(HttpClient client) : IChatModel
{
    private const string Api = "Gemini";
    private const string Url = "https://generativelanguage.googleapis.com/v1beta/interactions";

    public ChatReply Ask(string apiKey, ChatRequest request, Action<string> onText)
    {
        var headers = new Dictionary<string, string> { ["x-goog-api-key"] = apiKey };
        return GeminiStream.Read(EventStream.Ask(client, Api, Url, headers, QuestionOf(request)), onText);
    }

    /// <summary>
    /// The most answer tokens are not sent: Google counts the thinking too, which would cut answers off. How much a model thinks is
    /// left to Google, because the choices differ per model.
    /// </summary>
    private static JsonObject QuestionOf(ChatRequest request)
    {
        var question = new JsonObject
        {
            ["model"] = request.Model,
            ["system_instruction"] = request.Instructions,
            ["input"] = new JsonArray(request.Messages.SelectMany(StepsOf).ToArray()),
            ["tools"] = new JsonArray(request.Tools.Select(ToolOf).ToArray()),
            ["store"] = false,
            ["stream"] = true,
        };
        if (!request.MayUseTools)
        {
            question["generation_config"] = new JsonObject { ["tool_choice"] = "none" };
        }

        return question;
    }

    private static JsonNode ToolOf(ChatTool tool) => new JsonObject
    {
        ["type"] = "function",
        ["name"] = tool.Name,
        ["description"] = tool.Description,
        ["parameters"] = tool.Arguments.DeepClone(),
    };

    private static IEnumerable<JsonNode> StepsOf(ChatMessage message) => message switch
    {
        PilotMessage pilot => [TextStep("user_input", pilot.Text)],
        GuideMessage guide => [TextStep(GeminiStream.ModelOutput, guide.Text)],
        ToolRound round => StepsOf(round),
        _ => throw new NotSupportedException(message.GetType().Name),
    };

    private static JsonObject TextStep(string type, string text) => new() { ["type"] = type, ["content"] = new JsonArray(GeminiStream.TextPart(text)) };

    /// <summary>Everything Gemini gave goes back unchanged: Google checks its thoughts by their signatures.</summary>
    private static IEnumerable<JsonNode> StepsOf(ToolRound round)
    {
        var given = (IReadOnlyList<JsonObject>)round.Reply.SendBack;
        var results = round.Results.Select(result => (JsonNode)new JsonObject
        {
            ["type"] = "function_result",
            ["name"] = result.Call.Name,
            ["call_id"] = result.Call.Id,
            ["result"] = new JsonArray(GeminiStream.TextPart(result.Answer)),
        });
        return given.Select(step => step.DeepClone()).Concat(results);
    }
}
