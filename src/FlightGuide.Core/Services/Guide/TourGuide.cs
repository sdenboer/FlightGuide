using System.Globalization;
using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.Filters;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.Guide;

/// <summary>
/// Follows the flight: takes the readings of the sim, runs the lookups and answers what the page and the guide ask.
/// The lookups run on their own threads, so everything that changes is behind one lock.
/// </summary>
public sealed class TourGuide : ITourGuide
{
    /// <summary>The plane jumped this far in a second: a new flight or a teleport.</summary>
    private const double NewFlightJumpNm = 10;

    private const double SecondsPerMinute = 60;

    private readonly IClock clock;
    private readonly ISettingsStore settingsStore;
    private readonly ISelectedFilters filterChoices;
    private readonly FameRules fameRules;
    private readonly LocalLanguages localLanguages;
    private readonly AreaLookup search;
    private readonly ExploreArea explore;
    private readonly ActivityLog? log;

    private readonly Lock gate = new();
    private readonly CourseTracker course = new();
    private readonly RangeKeeper ranges = new();
    private readonly LookupLog lookups = new();
    private readonly Surroundings around = new();
    private readonly RoutePlaces route = new();
    private readonly ToldPlaces told = new();
    private readonly HeardStories heard;
    private readonly AreaStories areaStories;
    private readonly StoryPicker stories;
    private int flight;                                            // goes up with every new flight
    private string status = "starting";
    private string whyStoryOrSilence = "";
    private FlightReading? latest;
    private FlightMap map = FlightMap.Empty;
    private IReadOnlyList<Place> recommended = [];                 // the Recommendations of the latest guide book

    public TourGuide(
        IClock clock, ISettingsStore settingsStore, ISelectedFilters filterChoices, IPlaceStore placeStore, IRegionStore regionStore, FameRules fameRules,
        LocalLanguages localLanguages,
        IHeardStoriesStore heardStoriesStore, ActivityLog? log = null)
    {
        this.clock = clock;
        this.settingsStore = settingsStore;
        this.filterChoices = filterChoices;
        this.fameRules = fameRules;
        this.localLanguages = localLanguages;
        this.log = log;
        search = new AreaLookup(placeStore, regionStore, filterChoices);
        explore = new ExploreArea(placeStore, filterChoices, fameRules);
        heard = new HeardStories(heardStoriesStore);
        areaStories = new AreaStories(told, heard);
        stories = new StoryPicker(told, areaStories);
    }

    private double NowSeconds => clock.Now.ToUnixTimeMilliseconds() / 1000.0;

    /// <summary>The plane, or null when there is no flight. Call inside the lock.</summary>
    private FlightReading? Plane => status == GuideBook.OkStatus ? latest : null;

    // ----- the flight
    public void Update(FlightReading sample)
    {
        var now = NowSeconds;
        lock (gate)
        {
            if (latest is not null && EarthMath.DistanceNm(latest.Position, sample.Position) > NewFlightJumpNm)
            {
                log?.Detail("the plane jumped to another place: a new flight");
                StartNewFlight();
            }

            latest = sample;
            status = GuideBook.OkStatus;
            ranges.Record(sample, now);
            course.Record(sample, now, SettingsInUse());
        }
    }

    public void SimNotRunning(string newStatus)
    {
        lock (gate)
        {
            status = newStatus;
            route.Forget();
        }
    }

    public void SetFlightPlan(IReadOnlyList<LatLon> points, int? next)
    {
        lock (gate)
        {
            route.Follow(points, next);
        }
    }

    private void StartNewFlight()
    {
        flight++;
        course.ForgetHistory();
        ranges.Forget();
        lookups.ForgetLastRuns();
        around.Forget();
        told.Forget();
        areaStories.StartNewFlight();
        stories.StartNewFlight();
        route.Forget();
        recommended = [];
    }

    // ----- the lookups
    public bool IsLookupDue(LookupKind kind)
    {
        lock (gate)
        {
            return status == GuideBook.OkStatus && lookups.IsDue(kind, settingsStore.Current.LookupEverySeconds.Of(kind), NowSeconds);
        }
    }

    public void RunLookup(LookupKind kind)
    {
        FlightReading here;
        double direction;
        GuideSettings settings;
        IReadOnlySet<string> scoredArticles;
        int flightAtStart;
        lock (gate)
        {
            if (latest is null)
            {
                return;
            }

            here = latest;
            flightAtStart = flight;
            direction = course.Course ?? here.TrackDegrees;
            settings = SettingsInUse();
            scoredArticles = settings.NeedsSights() ? around.ScoredArticles : new HashSet<string>();
        }

        // The database is asked outside the lock; what it found is remembered inside it.
        var startedAt = NowSeconds;
        LookupResult? result = null;
        Exception? problem = null;
        try
        {
            result = Search(kind, here, direction, settings, scoredArticles);
        }
        catch (Exception problemFound)
        {
            problem = problemFound;
            log?.Failure($"{kind} lookup", problemFound);
        }

        lock (gate)
        {
            if (flight != flightAtStart)
            {
                return;                                            // about the place the plane has jumped away from
            }

            result?.Remember();
            around.ForgetFarAway(latest.Position, SettingsInUse().ForgetNm, filterChoices.Current);
            lookups.Record(kind, problem, NowSeconds);
            LogWhenSlow(kind, result, NowSeconds - startedAt);
        }
    }

    private void LogWhenSlow(LookupKind kind, LookupResult? result, double tookSeconds)
    {
        if (result is not null && lookups.IsSlowToTell(kind, tookSeconds, NowSeconds))
        {
            log?.Detail(string.Create(CultureInfo.InvariantCulture, $"{kind} lookup was slow: {tookSeconds:F1} s, {result.Found} found"));
        }
    }

    /// <summary>Asks the databases.</summary>
    private LookupResult Search(
        LookupKind kind, FlightReading here, double direction, GuideSettings settings, IReadOnlySet<string> scoredArticles)
    {
        switch (kind)
        {
            case LookupKind.Map:
                var onTheMap = search.FindOnMap(here, direction, settings, scoredArticles);
                return new LookupResult(onTheMap.Places.Count, () => around.Remember(onTheMap));
            case LookupKind.Wikipedia:
                return SearchWikipedia(here, direction, settings);
            default:
                var where = search.FindWhere(here);
                return new LookupResult(1, () => around.Remember(where, NowSeconds));
        }
    }

    private LookupResult SearchWikipedia(FlightReading here, double direction, GuideSettings settings)
    {
        var articles = search.FindWikipediaPlaces(here, direction, settings);
        var filters = filterChoices.Current;
        var question = new FamousQuestion(filters.Fame, string.Join(",", filters.Tags ?? []), Recommendations.RadiusNm(settings));
        var now = NowSeconds;
        bool isTimeForFamous;
        Locality? regionToTell;
        AreasBelow? alreadyFound;
        RouteQuestion? routeQuestion;
        lock (gate)
        {
            isTimeForFamous = around.IsTimeForFamous(here.Position, question, now);
            regionToTell = settings.NeedsStories() ? around.Where : null;
            alreadyFound = around.RegionArticlesOf;
            routeQuestion = route.ToSearch(new FameFilter(filters, fameRules), settings);
        }

        var famous = isTimeForFamous ? search.FindFamousPlaces(here, filters, settings) : null;
        var onRoute = routeQuestion is null ? null : search.FindRoutePlaces(routeQuestion);
        var past = isTimeForFamous && regionToTell is not null ? search.FindPastArticles(here) : null;
        var areas = regionToTell is null ? null : search.FindAreasBelow(here, regionToTell);
        var regionArticles = areas is null || areas.AreTheSameAs(alreadyFound) ? null : search.FindRegionArticles(areas);
        return new LookupResult(articles.Count, () =>
        {
            around.Remember(articles);
            if (famous is not null)
            {
                around.RememberFamous(famous, here.Position, question, now);
            }

            if (onRoute is not null)
            {
                route.Remember(routeQuestion!, onRoute);
            }

            around.PastArticles = past ?? around.PastArticles;
            if (regionArticles is not null)
            {
                around.RememberRegionArticles(regionArticles, areas!);
            }
        });
    }

    // ----- the guide book and the map
    public GuideBook CurrentGuideBook()
    {
        var updated = clock.Now.ToString("HH:mm:ss");
        lock (gate)
        {
            if (Plane is not { } plane)
            {
                return GuideBook.WithoutFlight(status, updated);
            }

            var written = new GuideBookWriter(plane, course, around, route, SettingsInUse(), filterChoices.Current, Fame())
                .Write(NowSeconds, updated, lookups.Problems());
            (map, recommended) = (written.Map, written.Recommended);
            return written.GuideBook;
        }
    }

    public FlightMap CurrentMap()
    {
        lock (gate)
        {
            return Plane is null ? FlightMap.Empty : map with { FlightPlan = route.Points };
        }
    }

    public ListedPlace? PlaceNow(MapMarker marker)
    {
        lock (gate)
        {
            return Plane is { } plane ? SelectedPlace.See(plane, marker, around, settingsStore.Current, Fame()) with { Marker = marker } : null;
        }
    }

    public ListedPlace? SeenNow(ListedPlace place)
    {
        lock (gate)
        {
            if (Plane is not { } plane)
            {
                return null;
            }

            if (around.IsBelow(place.Name, place.Wikidata))
            {
                return new ListedPlace { Name = place.Name, DistNm = 0, Side = Sides.RightBelow };
            }

            var shapes = around.Places.Concat(around.Famous)
                .Where(found => PlaceNames.AreSamePlace(found.Name, found.Wikidata, place.Name, place.Wikidata))
                .Select(found => found.Points)
                .ToList();
            if (shapes.Count == 0)
            {
                return null;
            }

            var seen = plane.SeeNearest(shapes);                     // a map outline and an article: the nearest, as for a story
            return new ListedPlace { Name = place.Name, DistNm = Math.Round(seen.DistanceNm, 1), Side = seen.Side };
        }
    }

    /// <summary>Your ticked places in this part of the map, without the ones you hid or picked (those have their own markers).</summary>
    public IReadOnlyList<MapMarker> Explore(MapBox box, int zoom)
    {
        var settings = settingsStore.Current;
        var picked = settings.PickedPlaces.Select(pick => pick.Id).ToHashSet();
        return [.. explore.Find(box, zoom, settings.Hidden()).Where(marker => marker.Id is null || !picked.Contains(marker.Id))];
    }

    /// <summary>
    /// Every name the guide may say, with the language of the country or province below (languages.json): the places around and below,
    /// the well-known ones, the towns, the province, and the places it is telling about with the map names near them. An article in a
    /// third language gets none: the voice reads that name as it is.
    /// </summary>
    public IReadOnlyList<LocalName> LocalNames(IReadOnlyList<ListedPlace>? toldAbout = null)
    {
        List<Place> found;
        List<string> names;
        string? language;
        lock (gate)
        {
            found = [.. around.Places, .. around.Famous, .. around.Towns];
            names = [.. around.Below.Values.Select(place => place.Name)];     // the road, river or area right below
            names.AddRange(new[] { around.Where?.Region }.OfType<string>());
            language = localLanguages.Of(around.Where);
        }

        if (language is null)
        {
            return [];
        }

        foreach (var told in toldAbout ?? [])
        {
            names.Add(told.Name);
            if (told.Marker is { } marker)
            {
                names.AddRange(MapNamesNear(new LatLon(marker.Lat, marker.Lon)));
            }
        }

        string? LanguageOf(Place place) =>
            place.Source != PlaceSource.Wikipedia || place.Language == language || place.Language == LocalName.English ? language : null;
        return [.. found
            .Select(place => new LocalName(place.Name, LanguageOf(place)))
            .Concat(names.Select(name => new LocalName(name, language)))
            .Distinct()];
    }

    /// <summary>The names are only for the pronunciation, so an answer does not fail without them.</summary>
    private IReadOnlyList<string> MapNamesNear(LatLon spot)
    {
        try
        {
            return search.FindMapNames(spot);
        }
        catch (Exception problem)
        {
            log?.Failure("Looking up names for the voice", problem);
            return [];
        }
    }

    // ----- speaking up
    public Story? NextStory(CommentaryType? asked = null)
    {
        lock (gate)
        {
            if (Plane is not { } plane)
            {
                return null;
            }

            var settings = settingsStore.Current;
            var story = stories.Pick(plane, around, Fame(), asked?.ToTellNow(settings) ?? settings, NowSeconds);
            LogWhenNew(stories.Why);
            return story;
        }
    }

    public string? OpeningNow(Story story)
    {
        if (story.Chapter is not null)
        {
            return story.Opening;
        }

        lock (gate)
        {
            if (Plane is not { } plane)
            {
                return null;
            }

            var seen = story.Places.Select(place => (place.Name, Sighting: plane.SeeNearest(place.Shapes))).ToList();
            return seen.Any(place => StoryReach.IsPassed(place.Sighting))
                ? null
                : string.Join(" ", seen.Select(place => StoryOpening.OfASight(place.Sighting.Side, place.Sighting.DistanceNm, PlaceNames.WithoutNote(place.Name))));
        }
    }

    public ListedPlace? WhereNow(Story story)
    {
        lock (gate)
        {
            if (Plane is not { } plane || story.Places[0] is not { Marker: { } marker } place)
            {
                return null;
            }

            var point = new LatLon(marker.Lat, marker.Lon);
            var seen = place.Shapes.Count > 0 ? plane.SeeNearest(place.Shapes) : plane.See(point);
            return new ListedPlace
            {
                Name = marker.Name, DistNm = Math.Round(seen.DistanceNm, 1), Side = seen.Side, Compass = StoryOpening.DirectionTo(plane.Position, point),
            };
        }
    }

    /// <summary>The guide looks for a story every second, so only a change goes in the log.</summary>
    private void LogWhenNew(string why)
    {
        if (why != whyStoryOrSilence)
        {
            whyStoryOrSilence = why;
            log?.Detail($"speaking up: {why}");
        }
    }

    public void GuideIsTalking(Story? story)
    {
        lock (gate)
        {
            stories.Said(story, NowSeconds);
        }
    }

    public ArticleTitle? RegionToFetch()
    {
        lock (gate)
        {
            var settings = settingsStore.Current;
            return settings.NeedsStories() && Plane is { } plane ? areaStories.ToFetch(around, plane.Position, settings) : null;
        }
    }

    public void RememberArticle(ArticleTitle article, IReadOnlyList<ArticleSection> sections)
    {
        lock (gate)
        {
            around.RememberArticle(article, sections);
        }
    }

    public void MarkTold(Story story)
    {
        MarkTold(story.Places);
        if (story.Chapter is { } chapter)
        {
            lock (gate)
            {
                areaStories.Told(chapter);
            }
        }
    }

    public void MarkHeard(RegionChapter chapter)
    {
        lock (gate)
        {
            heard.Add(new HeardStory(chapter.Article, chapter.Topic));
        }
    }

    public void MarkNamed(GuideBook guideBook, string answer) => MarkTold(ToldPlaces.NamedIn(answer, guideBook.EveryPlace()));

    private void MarkTold(IEnumerable<ListedPlace> places)
    {
        lock (gate)
        {
            foreach (var place in places)
            {
                told.Add(place, NowSeconds);
            }
        }
    }

    // ----- only when you ask
    public ListedPlace? WhatsNext()
    {
        lock (gate)
        {
            var settings = settingsStore.Current;
            return Plane is { } plane ? OnRequest.Next(plane, around.Famous, Fame(), told, settings.Hidden(), settings) : null;
        }
    }

    public TourPlan PlanTour()
    {
        lock (gate)
        {
            return Plane is { } plane ? OnRequest.Plan(plane, recommended, Fame(), told) : TourPlan.Empty;
        }
    }

    public IReadOnlyList<ListedPlace> ToldSoFar()
    {
        lock (gate)
        {
            return [.. told.InOrder.Select(entry => new ListedPlace
            {
                Name = entry.Place.Name,
                Type = entry.Place.Type,
                About = entry.Place.About,
                MinAgo = (int)Math.Round((NowSeconds - entry.Seconds) / SecondsPerMinute),
            })];
        }
    }

    private FameFilter Fame() => new(filterChoices.Current, fameRules);

    /// <summary>The settings with the ranges in use: the ones you chose (Custom) or the ones that follow the flight (Dynamic). Call inside the lock.</summary>
    private GuideSettings SettingsInUse()
    {
        var settings = settingsStore.Current;
        var rangesInUse = settings.RangeMode == RangeMode.Dynamic ? ranges.InUse ?? FlightRanges.LowAndSlow : settings.CustomRanges;
        return settings.WithRanges(rangesInUse);
    }

    /// <param name="Remember">What to do with the answer, inside the lock.</param>
    private sealed record LookupResult(int Found, Action Remember);
}
