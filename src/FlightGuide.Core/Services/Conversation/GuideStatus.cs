using System.Text.Json.Serialization;

namespace FlightGuide.Core.Services.Conversation;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum GuidePhase
{
    Off,
    NoKey,
    Loading,
    Ready,
    Thinking,
    Problem,
}

/// <summary>How the guide is, when FlightGuide itself talks. Only the phase decides anything; the text is for the page.</summary>
public sealed record GuideStatus(GuidePhase Phase, string Text)
{
    public static readonly GuideStatus Off = new(GuidePhase.Off, "off");
    public static readonly GuideStatus Loading = new(GuidePhase.Loading, "Loading…");
    public static readonly GuideStatus Ready = new(GuidePhase.Ready, "ready");
    public static readonly GuideStatus Thinking = new(GuidePhase.Thinking, "thinking…");

    [JsonIgnore]
    public bool IsReadyOrThinking => Phase is GuidePhase.Ready or GuidePhase.Thinking;
}
