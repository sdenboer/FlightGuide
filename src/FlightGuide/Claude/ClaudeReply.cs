using System.Text.Json.Nodes;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Claude;

/// <summary>What Claude answered: its content blocks (text, thinking, tool calls), why it stopped, and the tokens of the answer.</summary>
internal sealed record ClaudeReply(IReadOnlyList<JsonObject> Blocks, string? StopReason, long TokensOut)
{
    public const string ToolUse = "tool_use";

    public IEnumerable<JsonObject> OfType(params string[] types) => Blocks.Where(block => types.Contains(TypeOf(block)));

    public static string TypeOf(JsonObject block) => (string?)block["type"] ?? "";

    /// <summary>None when Claude stopped for another reason, such as too many tokens: a call may then be half finished.</summary>
    public IReadOnlyList<ToolCall> ToolCalls() => StopReason == ToolUse
        ? OfType(ToolUse).Select(call => new ToolCall((string)call["id"]!, (string)call["name"]!, call["input"]?.AsObject() ?? [])).ToList()
        : [];
}
