using System.Text.Json.Serialization;

namespace FlightGuide.Core.Domain.Settings;

/// <summary>What the guide sounds as if you hear them through.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HeadsetSound
{
    Off,
    Intercom,
    Radio,
    Handheld,
}
