using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.In;

namespace FlightGuide.Core.Ports;

/// <summary>
/// The JSON the page and Claude Desktop's tools get: snake_case, and fields that are not there are left out.
/// The shape is what the page and the Claude tools program read; the golden flights pin it down.
/// </summary>
public static class PageJson
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { AlwaysWriteStraightness } },
    };

    public static JsonNode? Of(GuideBook guideBook) => JsonSerializer.SerializeToNode(guideBook, Options);

    public static JsonNode? Of(IReadOnlyList<ListedPlace> places) => JsonSerializer.SerializeToNode(places, Options);

    /// <summary>The places as a list, or the sentence that says there are none.</summary>
    public static JsonNode? Of(PlaceAnswer answer)
    {
        return answer.Nothing is { } sentence ? JsonValue.Create(sentence) : JsonSerializer.SerializeToNode(answer.Places, Options);
    }

    /// <summary>"straightness": null is part of the guide book (the golden flights have it), unlike the other missing fields.</summary>
    private static void AlwaysWriteStraightness(JsonTypeInfo type)
    {
        if (type.Type != typeof(GuideBook))
        {
            return;
        }

        var straightness = type.Properties.First(property => property.Name == "straightness");
        straightness.ShouldSerialize = (_, _) => true;
    }
}
