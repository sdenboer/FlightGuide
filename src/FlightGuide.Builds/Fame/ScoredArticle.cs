using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Builds.Fame;

/// <summary>An article while its score is worked out.</summary>
internal sealed class ScoredArticle
{
    public required long PageId { get; init; }

    public required string Title { get; init; }

    public required LatLon Where { get; init; }

    public required string WikipediaType { get; init; }

    public string? Wikidata { get; init; }

    public bool OnAtlasObscura { get; init; }

    public string? Language { get; init; }

    public string? Description { get; init; }

    public long Length { get; init; }

    /// <summary>When it happened, for an event that Wikidata has a year of.</summary>
    public int? Year { get; init; }

    public double Views { get; set; }

    public long Population { get; set; }

    public bool WorldHeritage { get; set; }

    /// <summary>Null: too few people read it to ask Wikidata.</summary>
    public string? Kind { get; set; }

    public double Score { get; set; }

    /// <summary>The score in use on a tour it fits; 0 when it fits none.</summary>
    public double TourScore { get; set; }

    public IReadOnlyList<string> Tours { get; set; } = [];

    public bool OrdinaryTown { get; set; }

    /// <summary>The kind of <see cref="Core.Domain.Places.PastArticle"/>; null for an article that makes no story about the past.</summary>
    public string? Past { get; set; }
}
