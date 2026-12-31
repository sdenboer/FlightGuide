using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>The guide book and the page's map of one moment, made from the same lists.</summary>
/// <param name="Recommended">The articles of the Recommendations, for when the pilot asks for a tour.</param>
internal sealed record WrittenGuideBook(GuideBook GuideBook, FlightMap Map, IReadOnlyList<Place> Recommended);

/// <summary>Writes the guide book and the page's map from the flight and what the lookups found.</summary>
/// <param name="settings">With the ranges that are in use now.</param>
internal sealed class GuideBookWriter(
    FlightReading plane, CourseTracker course, Surroundings around, RoutePlaces route, GuideSettings settings, ActiveFilters filters, FameFilter fame)
{
    private const int PositionDecimals = 4;

    /// <summary>The kind of what is below you that you can float on.</summary>
    private const string WaterBelow = "water";

    /// <summary>
    /// The course is where you have been flying these last minutes. Right after a turn of more than this, it still points the old
    /// way for a few minutes; then "ahead on your course" would be behind you or off your wing (Amsterdam's suburbs when you have
    /// turned east), so there is no such list until the course has caught up with your track.
    /// </summary>
    private const double TurnedAwayFromCourseDegrees = 45;

    private readonly double? courseDegrees =
        course.Course is { } degrees && Math.Abs(EarthMath.AngleDifference(degrees, plane.TrackDegrees)) <= TurnedAwayFromCourseDegrees ? degrees : null;

    /// <param name="lookupProblem">What is wrong with the lookups, or null.</param>
    public WrittenGuideBook Write(double nowSeconds, string updated, string? lookupProblem)
    {
        // Your picks have their own list, so the other lists leave them out, as if they were hidden (but they are not).
        var withoutPicks = settings with { HiddenPlaces = [.. settings.HiddenPlaces, .. settings.PickedPlaces.Select(pick => new HiddenPlace(pick.Name, pick.Lat, pick.Lon))] };
        var hidden = withoutPicks.Hidden();
        var lists = new GuideBookListBuilder(plane, courseDegrees, nowSeconds, withoutPicks, fame).Build(around.Tracked);
        var picks = YourPicks.See(plane, settings, fame, around.ArticleOf);
        RecommendationsResult Recommend(IReadOnlySet<string> listed) => Recommendations.Pick(
            plane, around.Famous, fame, listed, hidden, settings.AroundNowNm(plane),
            onTheWay: lists.AheadNow.Count + lists.AheadCourse.Count + lists.Around.Count,
            Recommendations.RadiusNm(settings), Recommendations.MostOnPage(settings));

        var alongRoute = route.Ahead(plane, fame, hidden, lists.Shown, settings);
        var recommended = Recommend(lists.Shown);
        // Only the page has the list "Along GPS route". The guide does not, so it keeps every recommendation.
        var recommendedOnPage = alongRoute.Count == 0
            ? recommended.OnPage
            : Recommend(lists.Shown.Concat(alongRoute.Select(sight => PlaceNames.Simplify(sight.Name))).ToHashSet()).OnPage;

        var guideBook = WhereYouAre(nowSeconds, updated) with
        {
            LookupProblem = lookupProblem,
            YourPicks = NullWhenEmpty(picks.InGuideBook),
            AheadNow = lists.AheadNow,
            AheadCourse = lists.AheadCourse,
            Around = lists.Around,
            Passed = lists.Passed,
            // What is right below you is in "below": the guide gets no second side and distance for it. The page keeps it.
            Recommendations = NullWhenEmpty([.. recommended.InGuideBook.Where(place => !around.IsBelow(place.Name, place.Wikidata))]),
            NearbyTowns = NullWhenEmpty(NearbyTowns.Pick(plane, around.Towns, hidden, settings.NearbyTownsNm)),
            Cities = NullWhenEmpty(BigCities.Pick(plane, around.Famous, fame, hidden, settings.BigCitiesNm)),
        };
        return new WrittenGuideBook(guideBook, DrawMap(lists, recommendedOnPage, alongRoute, picks), recommended.Articles);
    }

    /// <summary>
    /// The guide book without the lists of places: the flight, and what is closest to it. Your tour may leave out towns or airports, so those
    /// have lookups of their own; the places along your path add the villages and the towns farther away.
    /// </summary>
    private GuideBook WhereYouAre(double nowSeconds, string updated)
    {
        var airport = NearestTownAndAirport.Of(plane, around.Airports.Concat(around.Places), settings.AirportTypes);
        return new GuideBook
        {
            Status = GuideBook.OkStatus,
            Updated = updated,
            Lat = Math.Round(plane.Latitude, PositionDecimals),
            Lon = Math.Round(plane.Longitude, PositionDecimals),
            AltFt = GuideBookNumbers.ToTens(plane.AltitudeFeet),
            AglFt = GuideBookNumbers.ToTens(plane.HeightAboveGroundFeet),
            SpeedKt = (int)Math.Round(plane.SpeedKnots),
            OnGround = plane.OnGround ? true : null,
            OnWater = IsOnWater() ? true : null,
            Heading = (int)Math.Round(plane.HeadingDegrees),
            Track = (int)Math.Round(plane.TrackDegrees),
            CourseName = course.Name,
            Tour = filters.TourFocus.Length > 0 ? filters.TourFocus : null,
            Straightness = course.Straightness,
            Skyline = Skyline.VisiblePeaks(plane, around.Peaks, settings),
            Country = around.Where is null ? null : around.Where.Country ?? "over the sea",
            Region = around.Where is null || around.Where.IsOverTheSea ? null : around.Where.RegionText,
            CrossedInto = around.CrossedInto(nowSeconds, settings),
            NearestTown = NearestTownAndAirport.Of(plane, around.Towns.Concat(around.Places), settings.TownTypes),
            Airport = airport is not null && airport.DistNm <= settings.AirportNm ? airport : null,
            Below = around.Below.Count > 0 ? around.Below.ToDictionary(entry => entry.Key, entry => entry.Value.Name) : null,
            PlacesBelow = NullWhenEmpty(PlacesBelow()),
            More = "Not listed here? Use the look or find tool.",
        };
    }

    /// <summary>Really inside the outline, not only near it: a runway beside a river does not count.</summary>
    private bool IsOnWater() =>
        plane.OnGround && around.Below.TryGetValue(WaterBelow, out var water) && EarthMath.Inside(plane.Position, water.Points);

    /// <summary>The places below you with an article, so the guide gets its text.</summary>
    private List<ListedPlace> PlacesBelow()
    {
        var found = around.Places.Concat(around.Famous).Where(place => place.Source == PlaceSource.Wikipedia).ToList();
        var below = new List<ListedPlace>();
        foreach (var place in around.Below.Values)
        {
            var article = found.FirstOrDefault(candidate => place.Wikidata is not null && candidate.Wikidata == place.Wikidata);
            if (article is null && !place.HasWikipediaArticle)
            {
                continue;
            }

            below.Add(fame.Describe(article, new ListedPlace
            {
                Name = place.Name,
                Type = place.Type,
                Wikipedia = true,
                Wikidata = place.Wikidata,
                DistNm = 0,
                Side = Sides.RightBelow,
            }));
        }

        return below;
    }

    private FlightMap DrawMap(PlaceListsResult lists, IReadOnlyList<FarSight> recommended, IReadOnlyList<FarSight> alongRoute, YourPicksResult picks)
    {
        var position = plane.Position.Rounded();
        return new FlightMap
        {
            Lat = position.Latitude,
            Lon = position.Longitude,
            Heading = (int)Math.Round(plane.HeadingDegrees),
            MagVar = plane.MagneticVariationDegrees is { } variation ? Math.Round(variation, 1) : null,
            SpeedKt = (int)Math.Round(plane.SpeedKnots),
            Track = (int)Math.Round(plane.TrackDegrees),
            Course = courseDegrees is { } degrees ? (int)Math.Round(degrees) : null,
            Ranges = new MapRanges(settings.AroundNm, settings.TrackAheadNm, settings.TrackWidthNm, settings.CourseAheadNm, settings.CourseWidthNm),
            Places =
            [
                .. lists.OnMap,
                .. recommended.Select(sight => MarkerOf(sight, MarkerLists.Recommendations)),
                .. alongRoute.Select(sight => MarkerOf(sight, MarkerLists.AlongRoute)),
                .. picks.OnPage.Select(pick => new MapMarker(
                    pick.Name, pick.Type, MarkerLists.YourPicks, pick.Filter, pick.Wikipedia, pick.Lat, pick.Lon, pick.Id, pick.About,
                    WikipediaLink: pick.WikipediaLink)),
            ],
            Recommendations = recommended,
            AlongRoute = alongRoute,
            Picks = picks.OnPage,
        };
    }

    private static MapMarker MarkerOf(FarSight sight, string list) => new(
        sight.Name, sight.Type, list, sight.Filter, Wikipedia: true, sight.Lat, sight.Lon, sight.Id, sight.About, WikipediaLink: sight.WikipediaLink);

    private static IReadOnlyList<ListedPlace>? NullWhenEmpty(IReadOnlyList<ListedPlace> places) => places.Count > 0 ? places : null;
}
