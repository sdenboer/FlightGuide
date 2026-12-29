namespace FlightGuide.Core.Domain.Places;

/// <summary>
/// The titles that Wikipedia's article about a province or state can have, for when its Wikidata number does not find it. The most precise
/// ones come first: "Lagos" alone is also a city.
/// </summary>
internal static class RegionTitles
{
    /// <summary>Between the names of a type that has two, "voivodeship|province".</summary>
    private const char BetweenTypes = '|';

    public static IReadOnlyList<string> Of(Locality where)
    {
        if (string.IsNullOrEmpty(where.Region))
        {
            return [];
        }

        var titles = new List<string>();
        foreach (var type in (where.RegionType ?? "").Split(BetweenTypes, StringSplitOptions.RemoveEmptyEntries))
        {
            titles.AddRange([$"{where.Region} ({type})", $"{type} of {where.Region}", $"{where.Region} {type}"]);
        }

        return [.. titles, where.Region];
    }
}
