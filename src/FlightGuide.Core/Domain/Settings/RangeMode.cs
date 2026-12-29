using System.Text.Json.Serialization;

namespace FlightGuide.Core.Domain.Settings;

/// <summary>How far and how wide the lists look.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RangeMode
{
    /// <summary>Four numbers you set yourself (look ahead, around you, course length, course window).</summary>
    Custom,

    /// <summary>The ranges follow the flight: your speed and your height above the ground.</summary>
    Dynamic,
}
