namespace FlightGuide.Core.Services.Conversation;

/// <summary>What the page shows about this session of the guide when FlightGuide itself talks: the status and the conversation.</summary>
public sealed class VoiceChatStatus
{
    private const int ConversationLinesKept = 40;

    private readonly Lock gate = new();
    private readonly Queue<ConversationLine> conversation = new();
    private GuideStatus status = GuideStatus.Off;
    private string? problem;

    public GuideStatus Status
    {
        get { lock (gate) { return status; } }
        set { lock (gate) { status = value; } }
    }

    /// <summary>In a few words why the guide has no answer or story, or null.</summary>
    public string? Problem
    {
        get { lock (gate) { return problem; } }
        set { lock (gate) { problem = value; } }
    }

    public void AddLine(Speaker who, string text, string time, bool byItself = false, bool isFromWikipedia = false)
    {
        lock (gate)
        {
            conversation.Enqueue(new ConversationLine(who, text, byItself, time, isFromWikipedia));
            if (conversation.Count > ConversationLinesKept)
            {
                conversation.Dequeue();
            }
        }
    }

    /// <summary>What the guide said last, apart from the empty answers ("…").</summary>
    public string? LastReply()
    {
        lock (gate)
        {
            return conversation.LastOrDefault(line => line.Who == Speaker.Guide && line.Text != EmptyAnswer)?.Text;
        }
    }

    public const string EmptyAnswer = "…";

    public VoiceChatState State(VoiceState voice)
    {
        lock (gate)
        {
            return new VoiceChatState(status, problem, conversation.ToList(), voice);
        }
    }
}
