namespace FlightGuide.Core.Domain.Places;

/// <summary>The country and province or state below you, for example Netherlands, Gelderland, province.</summary>
/// <param name="Wikidata">The Wikidata number of the province or state; null when the borders have none.</param>
/// <param name="IsAbolished">The province or state is on the map, but no longer exists.</param>
public sealed record Locality(
    string? Country, string? Region, string? RegionType, string? Wikidata = null, string? CountryWikidata = null, bool IsAbolished = false)
{
    /// <summary>Not over any country: the sea.</summary>
    public static Locality OverTheSea { get; } = new(null, null, null);

    public bool IsOverTheSea => Country is null;

    /// <summary>"Gelderland (province)", or an empty text over the sea.</summary>
    public string RegionText => string.IsNullOrEmpty(Region) ? "" : $"{Region} ({RegionType})";
}
