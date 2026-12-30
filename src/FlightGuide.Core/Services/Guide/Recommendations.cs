using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>What the famous places in view give: all of them for the page, the few for the guide book, and their articles.</summary>
internal sealed record RecommendationsResult(IReadOnlyList<FarSight> OnPage, IReadOnlyList<ListedPlace> InGuideBook, IReadOnlyList<Place> Articles);

/// <summary>
/// The places most worth a detour, in every direction, also to the side and behind you, where the lists along your path never look.
/// The page always shows them. The guide only gets the ones off the nose (where the pilot is looking, so "what's that in the
/// distance?"), and when the other lists have little to say, the best all around.
/// </summary>
internal static class Recommendations
{
    /// <summary>
    /// Off the nose: within 45 degrees of the heading, between half past ten and half past one on the clock, about what you see
    /// through the windscreen. It goes by the heading (where the nose points), not the track or course: "what's that ahead?"
    /// is about what the pilot sees.
    /// </summary>
    public const double NoseHalfAngleDegrees = 45;

    /// <summary>With fewer places than this ahead and around you, the guide gets the famous places all around too.</summary>
    public const int FewOnTheWay = 3;

    public const int MostInGuideBook = 3;

    /// <summary>When there is little else to say, the guide gets a few more, from all around.</summary>
    public const int MostInGuideBookWhenQuiet = 5;

    public const double LeastRadiusNm = 1;
    public const double MostRadiusNm = 100;
    public const int LeastOnPage = 1;
    public const int HighestMostOnPage = 20;

    /// <summary>
    /// How far around you to look for them: your own choice on the page ("Recommendations", 40 nm unless you change it), the same
    /// whatever your speed and height.
    /// </summary>
    public static double RadiusNm(GuideSettings settings) => Math.Clamp(settings.RecommendationsNm, LeastRadiusNm, MostRadiusNm);

    /// <summary>At most this many on the page: your own choice on the page (8 unless you change it).</summary>
    public static int MostOnPage(GuideSettings settings) => Math.Clamp(settings.RecommendationsCount, LeastOnPage, HighestMostOnPage);

    /// <summary>
    /// Picks them from the <paramref name="articles"/> with a score. <paramref name="listed"/> and <paramref name="hidden"/> are simple
    /// names (<see cref="PlaceNames.Simplify"/>): what the flight lists already show, and what you hid. Closer than
    /// <paramref name="aroundNm"/> is the other lists' business. <paramref name="onTheWay"/> is how many places are ahead and around you.
    /// </summary>
    public static RecommendationsResult Pick(
        FlightReading plane, IEnumerable<Place> articles, FameFilter fame, IReadOnlySet<string> listed, PlacesLeftOut hidden,
        double aroundNm, int onTheWay, double radiusNm, int mostOnPage)
    {
        var picked = PickBest([.. Candidates(plane, articles, fame, listed, hidden, aroundNm, radiusNm)], fame.Rules.Recommendations, mostOnPage);

        var inGuideBook = PickForGuideBook(picked, onTheWay);

        return new RecommendationsResult(
            [.. picked.OrderBy(sight => sight.Seen.DistanceNm).Select(sight => ForPage(sight, inGuideBook.Contains(sight)))],
            [.. inGuideBook.OrderBy(sight => sight.Seen.DistanceNm).Select(sight => ForGuideBook(sight, fame))],
            [.. picked.Select(sight => sight.Place)]);
    }

    private static List<Sight> PickForGuideBook(List<Sight> picked, int onTheWay)
    {
        var inGuideBook = picked.Where(sight => sight.Seen.IsOffTheNose(NoseHalfAngleDegrees)).Take(MostInGuideBook).ToList();
        if (onTheWay < FewOnTheWay)
        {
            inGuideBook.AddRange(picked.Except(inGuideBook).Take(MostInGuideBookWhenQuiet - inGuideBook.Count).ToList());
        }

        return inGuideBook;
    }

    private static FarSight ForPage(Sight sight, bool isInGuideBookToo)
    {
        var (place, seen) = (sight.Place, sight.Seen);
        var spot = seen.Spot.Rounded();
        return new FarSight(
            place.Name, place.Type, place.Filter, Math.Round(seen.DistanceNm, 1), seen.Clock, seen.Compass, isInGuideBookToo,
            spot.Latitude, spot.Longitude, sight.FitsTour, place.Id, place.AtlasObscuraLink, place.Description, place.WikipediaLink);
    }

    private static ListedPlace ForGuideBook(Sight sight, FameFilter fame) => fame.Describe(sight.Place, new ListedPlace
    {
        Name = sight.Place.Name,
        Type = sight.Place.Type,
        Wikipedia = true,
        DistNm = Math.Round(sight.Seen.DistanceNm),
        Clock = sight.Seen.Clock,
        Side = sight.Seen.Side,
        Compass = sight.Seen.Compass,
        HdgToFly = sight.Seen.HeadingToFly,
    });

    /// <summary>
    /// What is worth visiting, highest score first; the same place in two languages (The Hague, Den Haag) once, in English when
    /// there is one.
    /// </summary>
    private static IEnumerable<Sight> Candidates(
        FlightReading plane, IEnumerable<Place> articles, FameFilter fame, IReadOnlySet<string> listed, PlacesLeftOut hidden, double aroundNm, double radiusNm)
    {
        var known = new HashSet<string>();
        foreach (var place in fame.BestFirst(articles.Where(fame.IsWorthVisiting)))
        {
            var name = PlaceNames.Simplify(place.Name);
            var sighting = plane.See(place.Points[0]);
            var isNew = known.Add(name) & (place.Wikidata is null || known.Add(place.Wikidata));
            if (isNew && !listed.Contains(name) && !hidden.Contains(place) && sighting.DistanceNm > aroundNm && sighting.DistanceNm <= radiusNm)
            {
                yield return new Sight(place, sighting, fame.Fits(place), fame.ScoreOf(place));
            }
        }
    }

    /// <summary>
    /// The highest score, again and again. After each pick, what is close to it counts less, towns and other places apart, so the list
    /// spreads out. Up to half the spots go to places of your tour first, at most half are towns, and the last spot is for the best
    /// place on Atlas Obscura that is not picked yet.
    /// </summary>
    private static List<Sight> PickBest(List<Sight> candidates, RecommendationRules rules, int most)
    {
        var left = candidates.ToDictionary(sight => sight, sight => sight.Score);
        var picked = new List<Sight>();
        var mostTowns = (int)(most * rules.MostTownsShare);

        void PickUntil(int count, Func<Sight, bool> mayTake)
        {
            while (picked.Count < count)
            {
                var isRoomForTowns = picked.Count(sight => sight.IsTown) < mostTowns;
                var best = candidates.Where(sight => left.ContainsKey(sight) && mayTake(sight) && (isRoomForTowns || !sight.IsTown)).MaxBy(sight => left[sight]);
                if (best is null)
                {
                    return;
                }

                Take(best);
            }
        }

        void Take(Sight sight)
        {
            picked.Add(sight);
            left.Remove(sight);
            foreach (var close in left.Keys.Where(other => other.IsTown == sight.IsTown && Apart(other, sight) <= rules.CloseNm).ToList())
            {
                left[close] *= rules.CloseCountsAs;
            }
        }

        PickUntil(most / 2, sight => sight.FitsTour);
        PickUntil(most - Math.Min(rules.AtlasObscuraSpots, most - 1), _ => true);
        while (picked.Count < most
               && candidates.FirstOrDefault(sight => sight.Place.OnAtlasObscura && !sight.IsTown && left.ContainsKey(sight)
                                                     && picked.All(other => Apart(other, sight) > rules.AtlasObscuraApartNm)) is { } curious)
        {
            Take(curious);
        }

        PickUntil(most, _ => true);
        return picked;
    }

    private static double Apart(Sight one, Sight other) => EarthMath.DistanceNm(one.Place.Points[0], other.Place.Points[0]);

    private sealed record Sight(Place Place, Sighting Seen, bool FitsTour, double Score)
    {
        public bool IsTown => Place.Kind == PlaceKind.Town;
    }
}
