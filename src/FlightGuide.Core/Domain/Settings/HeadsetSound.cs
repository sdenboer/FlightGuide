using System.Text.Json.Serialization;

namespace FlightGuide.Core.Domain.Settings;

/// <summary>How much the guide sounds as if you hear them through an aviation headset.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HeadsetSound
{
    Off,
    Light,
    Medium,
    Strong,
}
