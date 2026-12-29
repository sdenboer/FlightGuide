namespace FlightGuide.Core.Domain.Places;

/// <summary>The outline of one country or province.</summary>
public sealed record BorderOutline(AreaOutline Outline, Locality Answer);

/// <summary>The rough outline of a desert, a mountain range or another landscape.</summary>
public sealed record LandscapeOutline(AreaOutline Outline, string Wikidata);

/// <summary>Which country, which province or state and which landscapes a point is in, from their outlines.</summary>
/// <param name="landscapes">The smallest first.</param>
public sealed class BorderMap(IReadOnlyList<BorderOutline> regions, IReadOnlyList<LandscapeOutline> landscapes)
{
    public Locality WhereIs(double latitude, double longitude)
    {
        foreach (var region in regions)
        {
            if (region.Outline.Contains(latitude, longitude))
            {
                return region.Answer;
            }
        }

        return Locality.OverTheSea;
    }

    /// <summary>The Wikidata numbers of the landscapes at a point, the smallest first.</summary>
    public IReadOnlyList<string> LandscapesAt(double latitude, double longitude) => 
        [.. landscapes.Where(landscape => landscape.Outline.Contains(latitude, longitude)).Select(landscape => landscape.Wikidata)];
}
