
namespace FlightGuide.Core.Domain.Filters;

/// <summary>An OpenStreetMap tag as it is, for example natural=peak.</summary>
public sealed record OsmTag(string Key, string Value);

/// <summary>A kind of map place, switched on or off. Defined by OpenStreetMap's own tags.</summary>
public sealed record MapFilter(string Id, string Label, string Group, bool DefaultOn, IReadOnlyList<OsmTag> Tags);

/// <summary>
/// A kind of Wikipedia article, by Wikipedia's own type labels. A broad one (landmark, building, event, no type) is too vague to
/// say what a place is: such an article only counts when Wikidata says it is something to see.
/// A filter with <paramref name="WikidataTypes"/> instead takes the articles that Wikidata gives one of those types (or a narrower
/// one: "aviation accident" also takes every aircraft crash), whatever Wikipedia's label. One article can be in several of them.
/// </summary>
public sealed record WikipediaFilter(
    string Id, string Label, bool DefaultOn, IReadOnlyList<string> Types, bool Broad = false, IReadOnlyList<string>? WikidataTypes = null)
{
    public bool ByWikidataType => WikidataTypes is { Count: > 0 };
}

/// <summary>A set of filters picked in one click, with what the guide focuses on.</summary>
/// <param name="Tags">The kinds of places that belong to it, as in fame.json ("history"). They come in at one Fame step lower, ticked or not.</param>
public sealed record TourPreset(string Id, string Label, string Focus, IReadOnlyList<string> MapFilters, IReadOnlyList<string> WikipediaFilters, IReadOnlyList<string>? Tags = null);

/// <summary>How well known a place must be to get into the guide book: Everything, Local, National or Famous.</summary>
public sealed record FameLevel(string Id, string Label, double MinimumScore, double TourMinimumScore, bool MapWithoutArticle)
{
    public FameThreshold Threshold => new(MinimumScore, TourMinimumScore, MapWithoutArticle);
}

/// <summary>A tour you made yourself.</summary>
public sealed record CustomTour(string Focus, IReadOnlyDictionary<string, bool> Ticks);

/// <summary>What you picked, as saved: the tour, the Fame step, the tours you made and the extra focus you typed.</summary>
public sealed record SavedFilterChoices(string? Tour, string? Fame, IReadOnlyDictionary<string, CustomTour> MyTours, string? ExtraFocus = null)
{
    public static SavedFilterChoices Nothing { get; } = new(null, null, new Dictionary<string, CustomTour>());
}

/// <summary>The filters, tours and Fame steps, and what they make of your choices.</summary>
public sealed class FilterCatalog
{
    /// <summary>Takes the articles without a type of their own.</summary>
    /// <summary>The ids of the Wikipedia filters start with this; the others are map filters.</summary>
    public const string WikipediaPrefix = "w_";

    public const string OtherArticles = WikipediaPrefix + "other";

    /// <summary>The tours you made have this before their name.</summary>
    public const string MyTourPrefix = "my:";

    /// <summary>Not tours to pick: they only exist as starting points in the tour window.</summary>
    public const string EveryDefault = "defaults";
    public const string NothingTicked = "scratch";

    private readonly Dictionary<string, string> mapFilterByType;

    public FilterCatalog(
        IReadOnlyList<MapFilter> mapFilters,
        IReadOnlyList<WikipediaFilter> wikipediaFilters,
        IReadOnlyList<TourPreset> tours,
        IReadOnlyList<FameLevel> fameSteps,
        string defaultTour,
        string defaultFame)
    {
        MapFilters = mapFilters;
        WikipediaFilters = wikipediaFilters;
        Tours = tours;
        FameSteps = fameSteps;
        DefaultTour = defaultTour;
        DefaultFame = defaultFame;
        mapFilterByType = mapFilters
            .SelectMany(filter => filter.Tags.Select(tag => (Type: $"{tag.Key} {tag.Value}".Replace('_', ' '), filter.Id)))
            .ToDictionary(entry => entry.Type, entry => entry.Id);
    }

    public IReadOnlyList<MapFilter> MapFilters { get; }

    public IReadOnlyList<WikipediaFilter> WikipediaFilters { get; }

    public IReadOnlyList<TourPreset> Tours { get; }

    public IReadOnlyList<FameLevel> FameSteps { get; }

    public string DefaultTour { get; }

    public string DefaultFame { get; }

    /// <summary>The filter a map place belongs to now, by its type. <paramref name="storedFilter"/> is the one the map was built with.</summary>
    public string MapFilterOf(string type, string storedFilter) => mapFilterByType.GetValueOrDefault(type, storedFilter);

    /// <summary>The Wikipedia filter an article belongs to, by Wikipedia's own type label.</summary>
    public string WikipediaFilterOf(string wikipediaType)
    {
        var filter = WikipediaFilters.FirstOrDefault(candidate => candidate.Types.Contains(wikipediaType));
        return filter?.Id ?? OtherArticles;
    }

    /// <summary>Every Wikidata type that a filter asks for: the only ones worth reading from the Wikipedia database.</summary>
    public IReadOnlyList<string> WikidataTypesInUse =>
        [.. WikipediaFilters.Where(filter => filter.ByWikidataType).SelectMany(filter => filter.WikidataTypes!).Distinct()];

    /// <summary>
    /// The first filter by Wikidata type that takes an article of these types and is ticked (any, when <paramref name="ticked"/>
    /// is null); null when there is none.
    /// </summary>
    public string? WikidataFilterOf(IReadOnlySet<string> wikidataTypes, IReadOnlySet<string>? ticked)
    {
        var filter = WikipediaFilters.FirstOrDefault(candidate =>
            candidate.ByWikidataType
            && (ticked is null || ticked.Contains(candidate.Id))
            && candidate.WikidataTypes!.Any(wikidataTypes.Contains));
        return filter?.Id;
    }

    /// <summary>Is this a broad Wikipedia filter, too vague to say what a place is?</summary>
    public bool IsBroad(string wikipediaFilterId) => WikipediaFilters.Any(filter => filter.Id == wikipediaFilterId && filter.Broad);

    /// <summary>The ticks, tour focus and fame bar that your saved choices make.</summary>
    public ActiveFilters Resolve(SavedFilterChoices saved)
    {
        var tour = PickedTour(saved);
        var fame = FameOf(saved);
        return new ActiveFilters(
            TicksOf(tour, saved)!,
            WithExtraFocus(FocusOf(tour, saved), saved.ExtraFocus),
            fame.Threshold,
            [.. FameSteps.OrderBy(step => step.MinimumScore).Select(step => step.Threshold)],
            Tours.FirstOrDefault(candidate => candidate.Id == tour)?.Tags);
    }

    /// <summary>Your Fame step, or the default one.</summary>
    public FameLevel FameOf(SavedFilterChoices saved)
    {
        return FameSteps.FirstOrDefault(step => step.Id == saved.Fame)
               ?? FameSteps.First(step => step.Id == DefaultFame);
    }

    /// <summary>Can this tour be picked? Ours and yours can; the starting points of the tour window cannot.</summary>
    public bool IsPickable(string tourId, SavedFilterChoices saved) => tourId is not (EveryDefault or NothingTicked) && TicksOf(tourId, saved) is not null;

    /// <summary>Every filter with its default on or off.</summary>
    public IReadOnlyDictionary<string, bool> Defaults()
    {
        var ticks = MapFilters.ToDictionary(filter => filter.Id, filter => filter.DefaultOn);
        foreach (var filter in WikipediaFilters)
        {
            ticks[filter.Id] = filter.DefaultOn;
        }

        return ticks;
    }

    /// <summary>The tour you picked, or the first one when it is gone.</summary>
    public string PickedTour(SavedFilterChoices saved)
    {
        var picked = string.IsNullOrEmpty(saved.Tour) ? DefaultTour : saved.Tour;
        return IsPickable(picked, saved) ? picked : DefaultTour;
    }

    /// <summary>The ticks of one of our tours or of yours ("my:name"). Null for a tour that does not exist.</summary>
    public IReadOnlyDictionary<string, bool>? TicksOf(string tourId, SavedFilterChoices saved)
    {
        var every = Defaults();
        if (tourId == EveryDefault)
        {
            return every;
        }

        if (tourId == NothingTicked)
        {
            return every.ToDictionary(tick => tick.Key, _ => false);
        }

        if (tourId.StartsWith(MyTourPrefix, StringComparison.Ordinal) && saved.MyTours.TryGetValue(tourId[MyTourPrefix.Length..], out var mine))
        {
            return every.ToDictionary(tick => tick.Key, tick => mine.Ticks.GetValueOrDefault(tick.Key, tick.Value));
        }

        var tour = Tours.FirstOrDefault(candidate => candidate.Id == tourId);
        return tour is null
            ? null
            : every.ToDictionary(tick => tick.Key, tick => tour.MapFilters.Contains(tick.Key) || tour.WikipediaFilters.Contains(tick.Key));
    }

    /// <summary>The tour's own focus, plus what you typed next to the tour picker. Yours adds to the tour's, it never replaces it.</summary>
    private static string WithExtraFocus(string focus, string? extra)
    {
        var tidy = Tidy(extra ?? "");
        return tidy.Length > 0 ? $"{focus}. Also focus on: {tidy}" : focus;
    }

    /// <summary>What you typed, without spaces around it or double ones in it.</summary>
    internal static string Tidy(string typed) => string.Join(' ', typed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private string FocusOf(string tourId, SavedFilterChoices saved)
    {
        if (tourId.StartsWith(MyTourPrefix, StringComparison.Ordinal))
        {
            var name = tourId[MyTourPrefix.Length..];
            var focus = saved.MyTours[name].Focus;
            return focus.Length > 0 ? $"{name}: {focus}" : name;
        }

        var tour = Tours.First(candidate => candidate.Id == tourId);
        return $"{tour.Label}: {tour.Focus}";
    }
}
