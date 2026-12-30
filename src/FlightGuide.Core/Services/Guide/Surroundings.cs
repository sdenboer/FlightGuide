using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>What the wide search for famous places depends on, apart from where you are.</summary>
internal sealed record FamousQuestion(FameThreshold Fame, string Tags, double RadiusNm);

/// <summary>Everything the lookups have found around the plane this flight.</summary>
internal sealed class Surroundings
{
    private const double SecondsPerMinute = 60;

    // The famous places all around are a wide search: not every second, but after 2 nm of flying, a minute, or another choice.
    private const double FamousEveryNm = 2;
    private const double FamousEverySeconds = 60;

    private readonly OrderedDictionary<string, TrackedPlace> tracked = [];
    private (LatLon Where, FamousQuestion Question, double Seconds)? famousAsked;
    private (Locality Where, double Seconds)? crossed;

    /// <summary>The places along your path, with how close you came to each.</summary>
    public IEnumerable<TrackedPlace> Tracked => tracked.Values;

    public IEnumerable<Place> Places => tracked.Values.Select(known => known.Place);

    /// <summary>
    /// The outlines of well-known places whose filter is not ticked: a story needs to know how near they are, but they are not in the guide book
    /// and not on the map.
    /// </summary>
    public IReadOnlyList<Place> StoryOutlines { get; private set; } = [];

    /// <summary>The Wikidata numbers of the articles with a fame score: the guide can tell a story about those.</summary>
    public IReadOnlySet<string> ScoredArticles =>
        Places.Where(place => place.Score > 0 || place.TourScore > 0).Select(article => article.Wikidata).OfType<string>().ToHashSet();

    /// <summary>
    /// The articles about the landscapes, the province or state and the country you are over, for when there is nothing else to tell.
    /// </summary>
    public IReadOnlyList<Place> RegionArticles { get; private set; } = [];

    /// <summary>What happened in this part of the world, for the same quiet moments.</summary>
    public IReadOnlyList<PastArticle> PastArticles { get; set; } = [];

    /// <summary>What there is to tell from each of those articles, once it is fetched.</summary>
    private readonly Dictionary<ArticleTitle, IReadOnlyList<RegionChapter>> chapters = [];

    /// <summary>What <see cref="RegionArticles"/> are about.</summary>
    public AreasBelow? RegionArticlesOf { get; private set; }

    public IReadOnlyList<DistantPeak> Peaks { get; private set; } = [];

    /// <summary>What passes your Fame step all around, also off your route.</summary>
    public IReadOnlyList<Place> Famous { get; private set; } = [];

    /// <summary>The cities and towns all around, whatever is ticked.</summary>
    public IReadOnlyList<Place> Towns { get; private set; } = [];

    /// <summary>The airports close by, whatever is ticked.</summary>
    public IReadOnlyList<Place> Airports { get; private set; } = [];

    /// <summary>What is right under the plane, by kind (road, water, area).</summary>
    public IReadOnlyDictionary<string, Place> Below { get; private set; } = new Dictionary<string, Place>();

    /// <summary>The country and province; null until the first lookup.</summary>
    public Locality? Where { get; private set; }

    /// <summary>Is this place what is right under the plane? An article about it is one spot, which can be miles away.</summary>
    public bool IsBelow(string name, string? wikidata) =>
        Below.Values.Any(below => PlaceNames.AreSamePlace(below.Name, below.Wikidata, name, wikidata));

    public void Forget()
    {
        tracked.Clear();
        StoryOutlines = [];
        RegionArticles = [];
        RegionArticlesOf = null;
        PastArticles = [];
        chapters.Clear();
        Peaks = [];
        Famous = [];
        Towns = [];
        Airports = [];
        Below = new Dictionary<string, Place>();
        Where = null;
        crossed = null;
        famousAsked = null;
    }

    public void Remember(IEnumerable<Place> found)
    {
        foreach (var place in found)
        {
            tracked[place.Id] = tracked.TryGetValue(place.Id, out var known) ? known.FoundAgain(place) : new TrackedPlace(place);
        }
    }

    public void Remember(MapFindings found)
    {
        Remember(found.Places);
        (StoryOutlines, Peaks, Towns, Airports, Below) = (found.StoryOutlines, found.Peaks, found.Towns, found.Airports, found.Below);
    }

    public bool IsTimeForFamous(LatLon here, FamousQuestion question, double nowSeconds) =>
        famousAsked is not { } asked || asked.Question != question || nowSeconds - asked.Seconds >= FamousEverySeconds
        || EarthMath.DistanceNm(asked.Where, here) >= FamousEveryNm;

    public void RememberFamous(IReadOnlyList<Place> found, LatLon here, FamousQuestion question, double nowSeconds)
    {
        Famous = found;
        famousAsked = (here, question, nowSeconds);
    }

    public void RememberArticle(ArticleTitle article, IReadOnlyList<ArticleSection> sections)
    {
        var past = PastArticles.FirstOrDefault(entry => TitleOf(entry.Article) == article);
        chapters[article] = past is null ? RegionChapter.AllIn(article, sections) : RegionChapter.StoryOf(article, past.Kind, sections);
    }

    public bool IsFetched(Place article) => chapters.ContainsKey(TitleOf(article));

    /// <summary>Empty as long as the article is not fetched yet.</summary>
    public IReadOnlyList<RegionChapter> ChaptersOf(Place article) => chapters.GetValueOrDefault(TitleOf(article), []);

    /// <summary>The next article to fetch, or null when every one is here.</summary>
    public ArticleTitle? RegionToFetch() => RegionArticles.Select(TitleOf).FirstOrDefault(title => !chapters.ContainsKey(title));

    public static ArticleTitle TitleOf(Place article) => new(article.Language ?? LocalName.English, article.Name);

    public void RememberRegionArticles(IReadOnlyList<Place> found, AreasBelow areas) => (RegionArticles, RegionArticlesOf) = (found, areas);

    public void Remember(Locality newWhere, double nowSeconds)
    {
        var enteredAnotherRegion = Where is not null && newWhere.RegionText != Where.RegionText && !newWhere.IsOverTheSea;
        if (enteredAnotherRegion)
        {
            crossed = (newWhere, nowSeconds);
        }

        Where = newWhere;
    }

    /// <summary>Drops places you have flown far away from, and those of filters you have switched off.</summary>
    public void ForgetFarAway(LatLon here, double forgetNm, ActiveFilters filters)
    {
        foreach (var (id, known) in tracked.ToList())
        {
            var place = known.Place;
            var isFarAway = EarthMath.DistanceNm(here, EarthMath.NearestPoint(here, place.Points)) > forgetNm;
            var isSwitchedOff = place.Source == PlaceSource.Map && !filters.Keeps(place.Filter);
            if (isFarAway || isSwitchedOff)
            {
                tracked.Remove(id);
            }
        }
    }

    /// <summary>"Utrecht (province), 3 min ago" for a while after you cross into another province or state.</summary>
    public string? CrossedInto(double nowSeconds, GuideSettings settings)
    {
        if (crossed is not { } crossing || nowSeconds - crossing.Seconds > settings.CrossedShowSeconds)
        {
            return null;
        }

        return $"{crossing.Where.RegionText}, {(int)Math.Round((nowSeconds - crossing.Seconds) / SecondsPerMinute)} min ago";
    }

    /// <summary>The article of a pick, when the lookups have found it.</summary>
    public Place? ArticleOf(PickedPlace pick)
    {
        var found = Places.Concat(Famous).ToList();
        var picked = found.FirstOrDefault(place => place.Id == pick.Id);
        return picked is null || picked.Source == PlaceSource.Wikipedia
            ? picked
            : found.FirstOrDefault(place => place.Source == PlaceSource.Wikipedia && place.Wikidata is not null && place.Wikidata == picked.Wikidata);
    }
}
