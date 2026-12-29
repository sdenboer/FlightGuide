using System.Text;
using System.Text.Json.Nodes;

namespace FlightGuide.Claude;

/// <summary>Reads the events of a streamed Claude answer into content blocks, a stop reason and the number of tokens.</summary>
internal static class ClaudeStream
{
    /// <summary>Calls <paramref name="onText"/> with each bit of text as it comes in.</summary>
    public static ClaudeReply Read(IEnumerable<JsonObject> events, Action<string> onText)
    {
        var blocks = new List<JsonObject>();
        var toolArguments = new Dictionary<int, StringBuilder>();
        var tokensOut = 0L;
        string? stopReason = null;

        foreach (var data in events)
        {
            var index = (int?)data["index"] ?? 0;
            switch ((string?)data["type"])
            {
                case "content_block_start":
                    var block = data["content_block"]!.DeepClone().AsObject();
                    blocks.Add(block);
                    if (ClaudeReply.TypeOf(block) == ClaudeReply.ToolUse)
                    {
                        toolArguments[blocks.Count - 1] = new StringBuilder();
                    }

                    break;
                case "content_block_delta":
                    ApplyDelta(blocks[index], toolArguments.GetValueOrDefault(index), data["delta"]!.AsObject(), onText);
                    break;
                case "message_delta":
                    stopReason = (string?)data["delta"]?["stop_reason"] ?? stopReason;
                    tokensOut = (long?)data["usage"]?["output_tokens"] ?? tokensOut;
                    break;
                case "error":
                    throw new InvalidOperationException((string?)data["error"]?["message"]);
            }
        }

        if (stopReason == ClaudeReply.ToolUse)                    // otherwise the arguments may be cut off halfway, and nobody needs them
        {
            foreach (var (index, arguments) in toolArguments)
            {
                blocks[index]["input"] = JsonNode.Parse(arguments.Length == 0 ? "{}" : arguments.ToString());
            }
        }

        return new ClaudeReply(blocks, stopReason, tokensOut);
    }

    private static void ApplyDelta(JsonObject block, StringBuilder? toolArguments, JsonObject delta, Action<string> onText)
    {
        var kind = (string?)delta["type"];
        switch (kind)
        {
            case "text_delta":
                var text = (string)delta["text"]!;
                block["text"] = ((string?)block["text"] ?? "") + text;
                onText(text);
                break;
            case "input_json_delta":
                toolArguments?.Append((string?)delta["partial_json"]);
                break;
            case "thinking_delta" or "signature_delta":
                // Thinking is sent back unchanged after a tool, signature included.
                var field = kind.Replace("_delta", "", StringComparison.Ordinal);
                block[field] = ((string?)block[field] ?? "") + (string?)delta[field];
                break;
        }
    }
}
