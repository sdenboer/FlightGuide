namespace FlightGuide.Core.Domain.Places;

/// <summary>The language of the local names by country and, where a country has several, by province or canton (languages.json).</summary>
public sealed record LocalLanguages(
    IReadOnlyDictionary<string, string> Countries, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Regions)
{
    /// <summary>The province wins over the country; null where no one language is clear.</summary>
    public string? Of(Locality? where)
    {
        if (where?.Country is not { } country)
        {
            return null;
        }

        var ofRegion = where.Region is { } region ? Regions.GetValueOrDefault(country)?.GetValueOrDefault(region) : null;
        return ofRegion ?? Countries.GetValueOrDefault(country);
    }
}
