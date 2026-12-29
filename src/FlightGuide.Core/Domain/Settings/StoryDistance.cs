using System.Text.Json.Serialization;

namespace FlightGuide.Core.Domain.Settings;

/// <summary>How far away the places are that the guide speaks up about. How many miles that is depends on your speed and height.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StoryDistance
{
    Close,
    Normal,
    Far,
}
