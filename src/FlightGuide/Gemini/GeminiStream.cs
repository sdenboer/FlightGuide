using System.Text;
using System.Text.Json.Nodes;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Gemini;

/// <summary>Reads the events of a streamed Gemini answer into its steps (thoughts, text and tool calls), whole again.</summary>
internal static class GeminiStream
{
    public const string ModelOutput = "model_output";

    private const string FunctionCall = "function_call";

    /// <summary>Gemini waits for the answers of its tools.</summary>
    private const string RequiresAction = "requires_action";

    public static ChatReply Read(IEnumerable<JsonObject> events, Action<string> onText)
    {
        var steps = new List<JsonObject>();
        var pieces = new StringBuilder();                          // of the text, or of the tool arguments, of the step that is coming in
        var ended = "";
        var tokensOut = 0L;
        foreach (var data in events)
        {
            switch ((string?)data["event_type"])
            {
                case "step.start":
                    steps.Add(data["step"]!.DeepClone().AsObject());
                    pieces.Clear();
                    break;
                case "step.delta":
                    ApplyDelta(steps[^1], pieces, data["delta"]!.AsObject(), onText);
                    break;
                case "step.stop":
                    Finish(steps[^1], pieces.ToString());
                    break;
                case "interaction.completed":
                    ended = (string?)data["interaction"]?["status"] ?? "";
                    tokensOut = (long?)data["interaction"]?["usage"]?["total_output_tokens"] ?? 0;
                    break;
                case "error":
                    throw new InvalidOperationException((string?)data["error"]?["message"]);
            }
        }

        return new ChatReply(ended == RequiresAction ? ToolCallsIn(steps) : [], ended, tokensOut, steps);
    }

    public static JsonObject TextPart(string text) => new() { ["type"] = "text", ["text"] = text };

    private static void ApplyDelta(JsonObject step, StringBuilder pieces, JsonObject delta, Action<string> onText)
    {
        switch ((string?)delta["type"])
        {
            case "text":
                var text = (string)delta["text"]!;
                pieces.Append(text);
                onText(text);
                break;
            case "arguments_delta":
                pieces.Append((string?)delta["arguments"]);
                break;
            case "thought_signature":
                step["signature"] = (string?)delta["signature"];
                break;
        }
    }

    private static void Finish(JsonObject step, string pieces)
    {
        if (pieces.Length == 0)
        {
            return;
        }

        switch ((string?)step["type"])
        {
            case ModelOutput:
                step["content"] = new JsonArray(TextPart(pieces));
                break;
            case FunctionCall:
                step["arguments"] = JsonNode.Parse(pieces);
                break;
        }
    }

    private static List<ToolCall> ToolCallsIn(List<JsonObject> steps) => steps
        .Where(step => (string?)step["type"] == FunctionCall)
        .Select(call => new ToolCall((string)call["id"]!, (string)call["name"]!, call["arguments"]?.AsObject() ?? []))
        .ToList();
}
