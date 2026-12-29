namespace FlightGuide.Builds.Wikipedia;

/// <summary>One geotagged article, as it goes in wiki.sqlite.</summary>
internal sealed class WikipediaArticle
{
    /// <summary>In how many Wikipedias a place must exist to be well known.</summary>
    private const int WellKnownFromLanguages = 30;

    /// <summary>Wikipedia's labels that do not say what a place is: a shipwreck or a battlefield is often only a "landmark".</summary>
    private static readonly string[] BroadTypes = ["landmark", "building", ""];

    public required string Title { get; init; }

    public required double Lat { get; init; }

    public required double Lon { get; init; }

    /// <summary>The language of the title.</summary>
    public required string Language { get; init; }

    public string? Wikidata { get; init; }

    /// <summary>Wikipedia's own type label ("city", "mountain"); empty when it has none.</summary>
    public required string Type { get; set; }

    public int Length { get; set; }

    /// <summary>In how many Wikipedias it exists.</summary>
    public int Languages { get; set; }

    public string? Description { get; set; }

    public bool IsWellKnownWithBroadType => Languages >= WellKnownFromLanguages && BroadTypes.Contains(Type);

    /// <summary>For an event or a well-known place with a broad type: every type Wikidata gives it.</summary>
    public IReadOnlySet<string>? Types { get; set; }

    /// <summary>For an event: when it happened.</summary>
    public int? Year { get; set; }

    /// <summary>The same place in another language: this one keeps its title, and gets the best of the rest.</summary>
    public void Add(WikipediaArticle other)
    {
        if (Type.Length == 0)
        {
            Type = other.Type;
        }

        Description ??= other.Description;
        Length = Math.Max(Length, other.Length);
        Languages = Math.Max(Languages, other.Languages);
    }
}
