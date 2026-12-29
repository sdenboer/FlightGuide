using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Guide;

/// <summary>
/// The big cities around you, for the guide only, so "what's that city in the distance?" has an answer: every Famous ordinary town, in
/// all directions. The page leaves them out, because there is nothing special to fly to.
/// </summary>
internal static class BigCities
{
    public static IReadOnlyList<ListedPlace> Pick(
        FlightReading plane, IEnumerable<Place> articles, FameFilter fame, PlacesLeftOut hidden, double radiusNm) =>
    [
        .. articles
            .Where(article => article.OrdinaryTown && article.Score >= fame.Rules.MinimumScore.Famous && !hidden.Contains(article))
            .Select(town => (Town: town, Seen: plane.See(town.Points[0])))
            .Where(entry => entry.Seen.DistanceNm <= radiusNm)
            .OrderBy(entry => entry.Seen.DistanceNm).ThenBy(entry => entry.Town.Name, StringComparer.Ordinal)
            .Select(entry => fame.Describe(entry.Town, new ListedPlace
            {
                Name = entry.Town.Name,
                DistNm = Math.Round(entry.Seen.DistanceNm),
                Clock = entry.Seen.Clock,
                Side = entry.Seen.Side,
                Compass = entry.Seen.Compass,
            })),
    ];
}
