using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Core.Domain.Places;

public enum PlaceSource
{
    Map,
    Wikipedia,
}

/// <summary>The three background lookups, each with its own schedule.</summary>
public enum LookupKind
{
    Map,
    Wikipedia,
    Borders,
}

/// <summary>The lists in the guide book that places are sorted into.</summary>
public enum PlaceList
{
    AheadNow,
    AheadCourse,
    Around,
    Passed,
}

/// <summary>
/// A named place: a point, a line (road, river) or an outline (lake, forest).
/// Wikidata: the place's Wikidata number (Q...), when the map or Wikipedia gives it; a map place and an article with the same
/// number are one place, whatever their names. Description: Wikidata's one line about it ("Castle in Utrecht, Netherlands"), and
/// Year the year an event happened, when Wikipedia's data has them.
/// MapArticle: the article that the map names for a map place, when it does.
/// AtlasObscuraSlug: the name of the place's page on Atlas Obscura, the guide to curious places ("grasberg-mine"), when it has one.
/// Only of an article, from the fame build: Kind (<see cref="PlaceKind"/>; null: hardly anyone reads it, so not known), Score how famous
/// it is, Tours the tags of the tours it fits, TourScore its score on those, and OrdinaryTown a town that people live in more than visit.
/// HasBroadType: Wikipedia only says "landmark", "building", "event" or nothing, which says too little about what it is.
/// </summary>
public sealed record Place(
    string Id,
    string Name,
    string Type,
    PlaceSource Source,
    string? Filter,
    IReadOnlyList<LatLon> Points,
    bool HasWikipediaArticle,
    string? Code = null,
    string? Language = null,
    string? Wikidata = null,
    string? Description = null,
    int? Year = null,
    string? AtlasObscuraSlug = null,
    string? Kind = null,
    double Score = 0,
    double TourScore = 0,
    IReadOnlyList<string>? Tours = null,
    bool OrdinaryTown = false,
    bool HasBroadType = false,
    ArticleTitle? MapArticle = null)
{
    public const string AtlasObscuraPages = "https://www.atlasobscura.com/places/";

    public bool OnAtlasObscura => AtlasObscuraSlug is not null;

    /// <summary>The place's page on Atlas Obscura, or null when it has none.</summary>
    public string? AtlasObscuraLink => AtlasObscuraSlug is null ? null : AtlasObscuraPages + AtlasObscuraSlug;

    /// <summary>The page of the place's Wikipedia article, or null when it is not known which article that is.</summary>
    public string? WikipediaLink => (Source == PlaceSource.Wikipedia ? new ArticleTitle(Language ?? LocalName.English, Name) : MapArticle)?.Link;
}

/// <summary>A named peak or volcano with an elevation, for the skyline.</summary>
public sealed record MapPeak(string Name, LatLon Location, string? ElevationText, bool HasWikipediaArticle);
