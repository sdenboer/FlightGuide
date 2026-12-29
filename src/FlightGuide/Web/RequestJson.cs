using System.Globalization;
using System.Text.Json;

namespace FlightGuide.Web;

/// <summary>Reads what the page sent. A value that is missing, or of another kind, is null.</summary>
internal static class RequestJson
{
    public static string? Text(this JsonElement body, string name) =>
        body.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    public static bool? Switch(this JsonElement body, string name) =>
        body.TryGetProperty(name, out var value) ? SwitchOf(value) : null;

    /// <summary>Numbers may come as text, as they were typed.</summary>
    public static double? Number(this JsonElement body, string name) =>
        body.TryGetProperty(name, out var value) ? NumberOf(value) : null;

    private static bool? SwitchOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };

    private static double? NumberOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => value.GetDouble(),
        JsonValueKind.String when double.TryParse(value.GetString(), CultureInfo.InvariantCulture, out var typed) => typed,
        _ => null,
    };
}
