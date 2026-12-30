using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>The four lists of the guide book: ahead now, ahead on your course, around you and passed.</summary>
/// <param name="Shown">The simple names of all of them, and of their articles.</param>
internal sealed record PlaceListsResult(
    IReadOnlyList<ListedPlace> AheadNow,
    IReadOnlyList<ListedPlace> AheadCourse,
    IReadOnlyList<ListedPlace> Around,
    IReadOnlyList<ListedPlace> Passed,
    IReadOnlyList<MapMarker> OnMap,
    IReadOnlySet<string> Shown);

/// <summary>Sorts every known place into the lists; <see cref="ListPicker"/> then picks the ones that fit.</summary>
/// <param name="course">The direction of the course, or null when there is none or you have turned away from it.</param>
internal sealed class GuideBookListBuilder(
    FlightReading plane, double? course, double nowSeconds, GuideSettings settings, FameFilter fame)
{
    private const double PassedAtLeastSecondsAgo = 30;
    private const double MovedAwayAgainNm = 0.2;
    private const double MinutesPerHour = 60;
    private const double SecondsPerMinute = 60;

    /// <summary>The towns and villages of the map.</summary>
    private static readonly HashSet<string> MapTowns = ["place city", "place town", "place village"];

    private readonly bool isMoving = plane.IsMoving(settings);

    public PlaceListsResult Build(IEnumerable<TrackedPlace> knownPlaces)
    {
        var tracked = knownPlaces.ToList();
        var places = tracked.Select(known => known.Place).ToList();
        var samePlaces = new SamePlaces(places);
        var bestArticles = fame.BestArticles(places, samePlaces);
        var keysWithArticle = places.Where(place => place.HasWikipediaArticle).Select(samePlaces.KeyOf).ToHashSet();
        var hidden = settings.Hidden();

        var candidates = new List<ListCandidate>();
        foreach (var known in tracked)
        {
            var place = known.Place;
            var isArticle = place.Source == PlaceSource.Wikipedia;
            if (isArticle && !fame.MayStandAlone(place))
            {
                continue;                                   // only there for the fame and story of the map's places
            }

            var seen = plane.SeeClosest(place.Points);
            known.RememberClosest(seen.DistanceNm, nowSeconds);

            var key = samePlaces.KeyOf(place);
            var bestArticle = bestArticles.GetValueOrDefault(key);
            var article = isArticle ? place : bestArticle;
            if (hidden.Contains(place) || IsOrdinaryTown(place, article) || !IsKnownWellEnough(article))
            {
                continue;
            }

            var item = fame.Describe(article, new ListedPlace
            {
                Name = place.Name, Type = place.Type, Wikipedia = keysWithArticle.Contains(key) ? true : null, Wikidata = place.Wikidata,
            });
            if (ListFor(known, seen, item) is var (list, rank, listed))
            {
                var score = bestArticle is null ? 0 : fame.ScoreOf(bestArticle);
                candidates.Add(new ListCandidate(list, rank, listed, place, key, score, seen.Spot, article?.WikipediaLink ?? place.WikipediaLink));
            }
        }

        return new ListPicker(settings).Pick(candidates);
    }

    private bool IsKnownWellEnough(Place? article) => article is null ? fame.Filters.Fame.MapWithoutArticle : fame.Passes(article);

    /// <summary>
    /// A town of the map without its own story to visit: its article says so, or it has no article. Ordinary towns are never listed;
    /// The guide knows them from nearby_towns and cities.
    /// </summary>
    private static bool IsOrdinaryTown(Place place, Place? article) =>
        place.Source == PlaceSource.Wikipedia ? place.OrdinaryTown
        : MapTowns.Contains(place.Type) && article?.OrdinaryTown != false;

    /// <summary>Which list the place belongs in, with its rank there and the details that list shows; null when it is in none.</summary>
    private (PlaceList List, double Rank, ListedPlace Listed)? ListFor(TrackedPlace known, Sighting seen, ListedPlace item) =>
        AheadNow(known.Place, seen, item) ?? AheadOnCourse(known.Place, item) ?? Passed(known, seen, item) ?? Around(seen, item);

    private (PlaceList, double, ListedPlace)? AheadNow(Place place, Sighting seen, ListedPlace item)
    {
        if (!isMoving
            || EarthMath.LineHit(plane.Position, plane.TrackDegrees, place.Points, settings.TrackAheadNm, settings.TrackWidthNm, settings.AheadMinNm) is not { } hit)
        {
            return null;
        }

        return (PlaceList.AheadNow, hit.AlongNm, item with
        {
            DistNm = Math.Round(hit.AlongNm, 1),
            Clock = seen.Clock,
            Side = seen.Side,
            EtaMin = Math.Round(MinutesTo(hit.AlongNm), 1),
            OffTrack = EarthMath.SideText(hit.SidewaysNm),
        });
    }

    private (PlaceList, double, ListedPlace)? AheadOnCourse(Place place, ListedPlace item)
    {
        if (!isMoving || course is not { } courseDegrees
            || EarthMath.LineHit(plane.Position, courseDegrees, place.Points, settings.CourseAheadNm, settings.CourseWidthNm) is not { } hit
            || hit.AlongNm <= settings.TrackAheadNm / 2)
        {
            return null;
        }

        return (PlaceList.AheadCourse, hit.AlongNm, item with
        {
            DistNm = Math.Round(hit.AlongNm, 1),
            EtaMin = Math.Round(MinutesTo(hit.AlongNm)),
            OffCourse = EarthMath.SideText(hit.SidewaysNm),
        });
    }

    private (PlaceList, double, ListedPlace)? Passed(TrackedPlace known, Sighting seen, ListedPlace item)
    {
        var secondsAgo = nowSeconds - known.ClosestAtSeconds!.Value;
        var wasPassed = isMoving && known.ClosestNm <= settings.PassedWidthNm
                        && secondsAgo >= PassedAtLeastSecondsAgo && secondsAgo <= settings.PassedWindowSeconds
                        && seen.DistanceNm > known.ClosestNm + MovedAwayAgainNm;
        if (!wasPassed)
        {
            return null;
        }

        return (PlaceList.Passed, secondsAgo, item with
        {
            MinAgo = (int)Math.Round(secondsAgo / SecondsPerMinute),
            DistNm = Math.Round(seen.DistanceNm, 1),
            Clock = seen.Clock,
            Side = seen.Side,
        });
    }

    private (PlaceList, double, ListedPlace)? Around(Sighting seen, ListedPlace item) => seen.DistanceNm <= settings.AroundNowNm(plane)
        ? (PlaceList.Around, seen.DistanceNm, item with { DistNm = Math.Round(seen.DistanceNm, 1), Clock = seen.Clock, Side = seen.Side })
        : null;

    private double MinutesTo(double distanceNm) => distanceNm / plane.SpeedKnots * MinutesPerHour;
}
