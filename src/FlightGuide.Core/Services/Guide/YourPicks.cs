using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

internal sealed record YourPicksResult(IReadOnlyList<MapPick> OnPage, IReadOnlyList<ListedPlace> InGuideBook);

/// <summary>The places you added to the guide book, closest first: where each one is from you now, with the minutes to get there when it is ahead.</summary>
internal static class YourPicks
{
    /// <summary>Within this angle of your track a pick is ahead, and gets a time to get there.</summary>
    private const double AheadDegrees = 45;

    /// <param name="articleOf">The article of a pick, when the lookups have found it.</param>
    public static YourPicksResult See(FlightReading plane, GuideSettings settings, FameFilter fame, Func<PickedPlace, Place?> articleOf)
    {
        var closestFirst = settings.PickedPlaces
            .Select(pick => (Pick: pick, Seen: plane.See(new LatLon(pick.Lat, pick.Lon))))
            .OrderBy(entry => entry.Seen.DistanceNm)
            .ToList();
        var isMoving = plane.IsMoving(settings);
        return new YourPicksResult(
            [.. closestFirst.Select(entry => ForPage(entry.Pick, entry.Seen, articleOf(entry.Pick)))],
            [.. closestFirst.Select(entry => fame.Describe(articleOf(entry.Pick), ForGuideBook(entry.Pick.Name, entry.Pick.Type, entry.Pick.Wikipedia, entry.Seen, isMoving)))]);
    }

    private static MapPick ForPage(PickedPlace pick, Sighting seen, Place? article) => new(
        pick.Id, pick.Name, pick.Type, pick.Filter, pick.Wikipedia, Math.Round(seen.DistanceNm, 1), seen.Clock, seen.Compass, pick.Lat, pick.Lon,
        article?.Description ?? pick.About, article?.WikipediaLink ?? pick.WikipediaLink);

    /// <summary>A place you chose yourself, with everything about where it is.</summary>
    public static ListedPlace ForGuideBook(string name, string type, bool hasArticle, Sighting seen, bool isMoving) => new()
    {
        Name = name,
        Type = type,
        Wikipedia = hasArticle ? true : null,
        DistNm = Math.Round(seen.DistanceNm, 1),
        Clock = seen.Clock,
        Side = seen.Side,
        Compass = seen.Compass,
        HdgToFly = seen.HeadingToFly,
        EtaMin = isMoving && seen.IsAlongTheTrack(AheadDegrees) ? Math.Round(seen.MinutesToGetThere, 1) : null,
    };
}
