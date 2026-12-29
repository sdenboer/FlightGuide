using System.Text.Json.Serialization;

namespace FlightGuide.Core.Domain.Places;

/// <summary>What the guide speaks up about: the place FlightGuide picked, or two when both are Famous.</summary>
/// <param name="IsFiller">A lesser-known place or the region, only because it has been quiet for a long time.</param>
/// <param name="Chapter">What to tell when the story is about the landscape, province, state or country you are over, or about its past; null for a place.</param>
/// <param name="Opening">What FlightGuide says itself before the AI's part of a story with a chapter; null for a place, because that depends on where you are by then.</param>
public sealed record Story(IReadOnlyList<ListedPlace> Places, bool IsFiller, RegionChapter? Chapter = null, string? Opening = null)
{
    public StoryKind Kind => Chapter switch
    {
        null => StoryKind.Sight,
        var chapter when PastArticle.Has(chapter) => StoryKind.Past,
        _ => StoryKind.Region,
    };
}

/// <summary>A place you can see, something that once happened in this part of the world, or the region you are over.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StoryKind
{
    Sight,
    Past,
    Region,
}
