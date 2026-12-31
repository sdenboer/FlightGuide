using System.Text.Json.Nodes;

namespace FlightGuide.Core.Ports.Out;

/// <summary>One AI's API. The conversation, the tools and the rules are the core's; how to say them to this AI is the adapter's.</summary>
public interface IChatModel
{
    /// <summary>
    /// Asks for the next part of the answer. Calls <paramref name="onText"/> with each bit of text as it comes in.
    /// Throws <see cref="ChatModelException"/> when the AI refuses, <see cref="ChatNotReachableException"/> without a connection, and
    /// <see cref="TimeoutException"/> when the answer stops halfway.
    /// </summary>
    ChatReply Ask(string apiKey, ChatRequest request, Action<string> onText);
}

/// <param name="MostAnswerTokens">The answer itself is never longer than this.</param>
/// <param name="MayUseTools">False: answer with what you have.</param>
/// <param name="MayThinkFirst">True: the AI may take a few seconds to think before it answers. Its thinking is never said.</param>
public sealed record ChatRequest(
    string Model, int MostAnswerTokens, string Instructions, IReadOnlyList<ChatMessage> Messages, IReadOnlyList<ChatTool> Tools, bool MayUseTools,
    bool MayThinkFirst = false);

public abstract record ChatMessage;

public sealed record PilotMessage(string Text) : ChatMessage;

public sealed record GuideMessage(string Text) : ChatMessage;

/// <summary>The guide used tools before it answered: its reply, what it said out loud in it, and what the tools gave.</summary>
public sealed record ToolRound(ChatReply Reply, string Said, IReadOnlyList<ToolResult> Results) : ChatMessage;

/// <param name="Arguments">A JSON schema.</param>
public sealed record ChatTool(string Name, string Description, JsonObject Arguments);

public sealed record ToolCall(string Id, string Name, JsonObject Arguments);

public sealed record ToolResult(ToolCall Call, string Answer);

/// <summary>What came back, apart from the text.</summary>
/// <param name="Ended">Why it stopped, in the AI's own word, for the log.</param>
/// <param name="SendBack">The reply as the AI gave it (its thinking, signatures and so on). Only its own adapter looks inside.</param>
public sealed record ChatReply(IReadOnlyList<ToolCall> ToolCalls, string Ended, long TokensOut, object SendBack);

/// <summary>The AI said no (a wrong key, too many requests): the message is what the AI's company says.</summary>
/// <param name="status">The HTTP status of the answer.</param>
/// <param name="isKeyRefused">The AI does not accept your key.</param>
public sealed class ChatModelException(string api, int status, string reason, bool isKeyRefused = false) : Exception($"{api} API {status}: {reason}")
{
    private const int FirstServerError = 500;

    public int Status => status;

    public bool IsKeyRefused => isKeyRefused;

    /// <summary>The trouble is at the AI's side, such as too many people asking: the same question can work a moment later.</summary>
    public bool IsTemporary => status >= FirstServerError;
}
