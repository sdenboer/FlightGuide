using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Guide;

/// <summary>
/// The cities and towns near you, at every clock position and whatever tour you fly: what a pilot sees out of any window
/// ("what's that big city on my left?"). Many tours do not tick towns, and the lists along your path and recommendations (famous
/// places off the nose) both missed Apeldoorn 6 nm off the left wing while it was the biggest thing out there.
/// </summary>
internal static class NearbyTowns
{
    /// <summary>The map filter of "place city" and "place town".</summary>
    public const string TownsFilter = "towns";

    /// <summary>At most this many, closest first.</summary>
    public const int Most = 5;

    /// <summary>
    /// The map has a town as one point at its centre. Roughly how far its built-up area reaches from there, so that over a
    /// city's edge it is not "6 nm away": a city about 2 nm (Apeldoorn, Deventer), a town about 0.7 nm.
    /// </summary>
    public const double CityReachNm = 2;

    public const double TownReachNm = 0.7;

    private const string CityType = "place city";
    private const string TownType = "place town";

    public static bool IsTown(Place place) => place.Source == PlaceSource.Map && (place.Type == CityType || place.Type == TownType);

    /// <summary>Roughly how far the built-up area of a city or town reaches from its point; 0 for anything else.</summary>
    public static double ReachNm(string type) => type switch
    {
        CityType => CityReachNm,
        TownType => TownReachNm,
        _ => 0,
    };

    /// <summary>
    /// The closest ones, each name once, leaving out the <paramref name="hidden"/> ones. edge_nm is how far
    /// to the edge of the built-up area (0: you are over it).
    /// </summary>
    public static IReadOnlyList<ListedPlace> Pick(FlightReading plane, IEnumerable<Place> towns, PlacesLeftOut hidden, double radiusNm)
    {
        return [.. towns
            .Where(IsTown)
            .Select(town => (Town: town, Seen: plane.See(town.Points[0])))
            .Where(entry => entry.Seen.DistanceNm <= radiusNm && !hidden.Contains(entry.Town))
            .OrderBy(entry => entry.Seen.DistanceNm)
            .DistinctBy(entry => PlaceNames.Simplify(entry.Town.Name))
            .Take(Most)
            .Select(entry => new ListedPlace
            {
                Name = entry.Town.Name,
                Type = entry.Town.Type,
                Wikipedia = entry.Town.HasWikipediaArticle ? true : null,
                DistNm = Math.Round(entry.Seen.DistanceNm, 1),
                EdgeNm = Math.Round(Math.Max(0, entry.Seen.DistanceNm - ReachNm(entry.Town.Type)), 1),
                Clock = entry.Seen.Clock,
                Side = entry.Seen.Side,
                Compass = entry.Seen.Compass,
                Wikidata = entry.Town.Wikidata,
            })];
    }
}
