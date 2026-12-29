using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Conversation;

/// <param name="Problem">In a few words why the guide has no answer or story, until the next question or answer. Null: nothing is wrong.</param>
public sealed record VoiceChatState(
    GuideStatus Status,
    string? Problem,
    IReadOnlyList<ConversationLine> Conversation,
    VoiceState Voice);

public enum Speaker
{
    You,
    Guide,
}

/// <param name="IsFromWikipedia">Read word for word: the page then says where it is from.</param>
public sealed record ConversationLine(Speaker Who, string Text, bool ByItself, string Time, bool IsFromWikipedia = false);

/// <param name="Reading">What is being read aloud, or null.</param>
/// <param name="Telling">What the guide is speaking up about, from its first word until a while after the last; or null.</param>
/// <param name="IsQuiet">You pressed the quiet key: the guide does not talk by itself.</param>
public sealed record VoiceState(
    bool Ready, string? Problem, string? WhisperOn, bool IsTalking, SectionBeingRead? Reading, PlaceBeingTold? Telling, bool IsQuiet);

/// <summary>The place that the guide speaks up about, the first one when there are two.</summary>
/// <param name="Now">How it is seen from the plane now.</param>
public sealed record PlaceBeingTold(StoryKind Kind, MapMarker Place, ListedPlace Now);

/// <summary>A section of a Wikipedia article: the address of the article, and the section as the page calls it.</summary>
public sealed record SectionBeingRead(string Link, string Section);

public sealed record TestVoiceResult(bool Ok, string? Message);
