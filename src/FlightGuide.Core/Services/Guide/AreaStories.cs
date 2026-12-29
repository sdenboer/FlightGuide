using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>
/// The stories for when there is nothing to point out: first what once happened in this part of the world, in the order of
/// <see cref="PastArticle.BestFirst"/>, and then the landscapes, province, state and country you are over.
/// A story you never heard comes first, on this flight or an earlier one; without one, the story you heard longest ago. Never one twice in a flight.
/// </summary>
internal sealed class AreaStories(ToldPlaces told, HeardStories heard)
{
    private readonly List<RegionChapter> toldChapters = [];               // this flight, the latest last
    private int heardBeforeThisFlight = heard.Count;                      // so that not every flight begins with the same opening

    /// <summary>The next article to fetch, or null when every one that is needed now is here.</summary>
    public ArticleTitle? ToFetch(Surroundings around, LatLon here, GuideSettings settings) =>
        around.RegionToFetch() ?? (Best(around, here, settings, hasTimeForALongOne: true) is { Chapter: null } best ? Surroundings.TitleOf(best.Article) : null);

    /// <param name="hasTimeForALongOne">Otherwise only a story about a region.</param>
    public (Place Article, RegionChapter Chapter)? Next(Surroundings around, LatLon here, GuideSettings settings, bool hasTimeForALongOne) =>
        Best(around, here, settings, hasTimeForALongOne) is { Chapter: { } chapter } best ? (best.Article, chapter) : null;

    public string OpeningOf(Place article, RegionChapter chapter, LatLon here)
    {
        var name = PlaceNames.WithoutNote(article.Name);
        var pastStoriesTold = toldChapters.Count(PastArticle.Has);
        if (PastArticle.Has(chapter))
        {
            return StoryOpening.OfThePast(name, here, article.Points[0], heardBeforeThisFlight + pastStoriesTold);
        }

        var isToldBefore = toldChapters.Any(earlier => earlier.Article == chapter.Article);
        var turn = heardBeforeThisFlight + toldChapters.Count - pastStoriesTold;
        return isToldBefore ? StoryOpening.OfTheSameRegion(name, turn) : StoryOpening.OfARegion(name, turn);
    }

    public void Told(RegionChapter chapter) => toldChapters.Add(chapter);

    public void StartNewFlight()
    {
        toldChapters.Clear();
        heardBeforeThisFlight = heard.Count;
    }

    private Candidate? Best(Surroundings around, LatLon here, GuideSettings settings, bool hasTimeForALongOne)
    {
        var hidden = settings.Hidden();
        var past = hasTimeForALongOne ? AboutThePast(around, here) : [];
        return past.Concat(AboutTheRegions(around))
            .Where(candidate => !hidden.Contains(candidate.Article))
            .MinBy(candidate => heard.HowRecent(new HeardStory(Surroundings.TitleOf(candidate.Article), candidate.Topic)));       // the first one when there are more
    }

    /// <summary>Never two of the same kind in a row, and none with too little text.</summary>
    private IEnumerable<Candidate> AboutThePast(Surroundings around, LatLon here)
    {
        var latestTopic = toldChapters.LastOrDefault()?.Topic;
        return PastArticle.BestFirst(here, around.PastArticles)
            .Where(entry => entry.Kind != latestTopic && !told.Contains(entry.Article.Name, entry.Article.Wikidata))
            .Select(entry => new Candidate(entry.Article, entry.Kind, around.ChaptersOf(entry.Article).FirstOrDefault()))
            .Where(candidate => candidate.Chapter is not null || !around.IsFetched(candidate.Article));
    }

    /// <summary>
    /// The topics take turns, starting with the one after the latest story, so two stories in a row are never about the same when there is
    /// another. Of a topic the first region that has it: the smallest landscape before the big one, the province and the country.
    /// </summary>
    private IEnumerable<Candidate> AboutTheRegions(Surroundings around) =>
        around.RegionArticles
            .SelectMany(region => around.ChaptersOf(region).Select(chapter => new Candidate(region, chapter.Topic, chapter)))
            .Where(candidate => !toldChapters.Contains(candidate.Chapter!))
            .OrderBy(candidate => TurnsUntil(candidate.Topic));

    /// <summary>The land comes when no region has another topic left, and an introduction after that.</summary>
    private int TurnsUntil(string topic)
    {
        var inTurn = RegionChapter.TopicsInTurn;
        if (!inTurn.Contains(topic))
        {
            return topic == RegionChapter.Land ? inTurn.Length : inTurn.Length + 1;
        }

        var latest = toldChapters.FindLast(chapter => inTurn.Contains(chapter.Topic))?.Topic ?? inTurn[^1];
        return (inTurn.IndexOf(topic) - inTurn.IndexOf(latest) - 1 + inTurn.Length) % inTurn.Length;
    }

    /// <param name="Topic">The topic of the chapter, also when that is not here yet.</param>
    /// <param name="Chapter">Null as long as the article is not fetched.</param>
    private sealed record Candidate(Place Article, string Topic, RegionChapter? Chapter);
}
