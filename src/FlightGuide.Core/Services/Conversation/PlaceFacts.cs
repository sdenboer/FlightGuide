using System.Collections.Concurrent;
using System.Globalization;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Guide;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>
/// The Wikipedia texts of the places around you, for when FlightGuide itself talks. <see cref="Step"/> collects them in the background while
/// you fly; a question only reads what is already here, so it never waits for the internet.
/// </summary>
public sealed class PlaceFacts(ITourGuide guide, IPlaceStore places, IArticleTexts articles, ISettingsStore settings, ActivityLog log, IClock clock)
{
    /// <summary>For one question: more texts make it slower and dearer.</summary>
    private const int MostPlacesPerQuestion = 3;

    /// <summary>For "tell me more": the places the guide just named, next to the texts it already had.</summary>
    private const int MostNamedPlaces = 3;

    /// <summary>Only the most likely places get their history: that is one request for each place.</summary>
    private const int PlacesWithHistory = 12;

    /// <summary>As far as the guide book ever looks for a place with an article.</summary>
    private const double LookForArticlesNm = Recommendations.MostRadiusNm;

    /// <summary>The article of a selected place can have its spot a little further away than the place itself.</summary>
    private const double BeyondSelectedPlaceNm = 10;

    /// <summary>At most 30 requests a minute; Wikipedia allows 200 to an app that says who it is.</summary>
    private static readonly TimeSpan BetweenRequests = TimeSpan.FromSeconds(2);

    /// <summary>Enough for the background to look (every 5 seconds) and to fetch the text.</summary>
    private static readonly TimeSpan LongestWaitForAStory = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan WhenIdle = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan AfterAProblem = TimeSpan.FromMinutes(1);

    /// <summary>Every place with an article this session, by <see cref="KeyOf"/>. Written in the background, read by the questions.</summary>
    private readonly ConcurrentDictionary<string, KnownPlace> known = new();

    /// <summary>The place the pilot named last: its text comes first.</summary>
    private volatile string? namedByPilot;

    /// <summary>The places of the story that waits for its text; often they are not in the guide book. Their texts come first.</summary>
    private volatile IReadOnlyList<ListedPlace> waitingForStory = [];

    private readonly ConcurrentDictionary<string, DateTimeOffset> storyWaitsSince = new();

    /// <summary>Wikipedia wants one request at a time, and a selected place is fetched outside the background loop.</summary>
    private readonly Lock fetching = new();

    /// <summary>Wikipedia can ask to wait. Then articles have no picture until this time.</summary>
    private DateTimeOffset picturesAgainAt;

    private string lastProblem = "";

    /// <summary>The places whose texts went along with the latest request.</summary>
    public IReadOnlyList<ListedPlace> Sent { get; private set; } = [];

    // ----- for a question
    /// <summary>The texts for what the pilot asks, one for each place; empty when there are none yet.</summary>
    public string ForQuestion(GuideBook guideBook, string question, string lastAnswer)
    {
        var knownPlaces = known.Values.Select(entry => entry.Place).ToList();
        var bestFirst = FactPicker.BestFirst(guideBook);
        if (NamedPlaces.In(question, bestFirst.Concat(knownPlaces)).FirstOrDefault() is { } named)
        {
            namedByPilot = KeyOf(named);
        }

        var withSide = guideBook.EveryPlace().Where(place => place.Side is not null).ToList();
        string Heading(ListedPlace place) =>                         // a side the guide book has is not said twice: the two could differ
            withSide.Any(listed => PlaceNames.AreSamePlace(listed.Name, listed.Wikidata, place.Name, place.Wikidata)) ? place.Name : NameAndWhereItIs(place);

        return TextsOf(FactPicker.ForQuestion(question, lastAnswer, bestFirst, knownPlaces), heading: Heading);
    }

    /// <summary>For "tell me more": the same texts again, and nothing to wander off to. When the AI chose the topic, also the places it named.</summary>
    public string ForMore(Topic topic, string lastAnswer)
    {
        var named = topic.IsCertain ? [] : ToldPlaces.NamedIn(lastAnswer, known.Values.Select(entry => entry.Place)).Take(MostNamedPlaces);
        return TextsOf(topic.Places.Concat(named).DistinctBy(KeyOf), MostPlacesPerQuestion + MostNamedPlaces, heading: NameAndWhereItIs);
    }

    /// <summary>
    /// "Name (behind on the right, 2.3 nm)": a text can be about a place that is in no list of the guide book, and then the AI makes up a side.
    /// Only the name when the place is not found nearby, such as a region.
    /// </summary>
    private string NameAndWhereItIs(ListedPlace place)
    {
        if (guide.SeenNow(place) is not { } seen)
        {
            return place.Name;
        }

        var where = seen.Side == Sides.RightBelow ? seen.Side : string.Create(CultureInfo.InvariantCulture, $"{seen.Side}, {seen.DistNm:0.#} nm");
        return $"{place.Name} ({where})";
    }

    /// <summary>
    /// Can the guide tell this story now? Not while a text is still to come: the background fetches it first, and the guide asks again
    /// a second later. After <see cref="LongestWaitForAStory"/> it is told without.
    /// </summary>
    public bool IsReadyFor(Story story)
    {
        if (story.Chapter is { } chapter)
        {
            var region = story.Places[0];
            known[KeyOf(region)] = new KnownPlace(region, chapter.Article, new ArticleText(chapter.Text, History: "", Rest: ""));
        }

        var missing = story.Places.Where(IsTextToCome).ToList();
        if (missing.Count == 0)
        {
            return true;
        }

        waitingForStory = missing;
        var waitsSince = missing.Min(place => storyWaitsSince.GetOrAdd(KeyOf(place), clock.Now));
        return clock.Now - waitsSince >= LongestWaitForAStory;
    }

    private bool IsTextToCome(ListedPlace place) => !known.TryGetValue(KeyOf(place), out var entry) || entry is { Article: not null, Text: null };

    /// <summary>The texts of the places the guide speaks up about.</summary>
    public string ForStory(Story story) => TextsOf(story.Places, text: article => article.ForASight());

    /// <summary>
    /// The text of the place the pilot selected. Unlike a question this waits for Wikipedia when the text is not here yet, because it is
    /// all the guide has to tell. Empty without an article, or when Wikipedia cannot be reached.
    /// </summary>
    public string ForSelected(ListedPlace place)
    {
        log.Conversation(string.Create(CultureInfo.InvariantCulture, $"selected place: {place.Name}, {place.Side}, {place.DistNm:0.#} nm"));
        FetchSelected(place);
        return TextsOf([place]);
    }

    /// <summary>The introduction to read aloud of a place the guide speaks up about. Empty without an English article, or when it is not here yet.</summary>
    public string EnglishIntroductionOf(ListedPlace place) =>
        known.GetValueOrDefault(KeyOf(place)) is { Article.IsEnglish: true, Text: { } text } ? text.Introduction : "";

    /// <summary>The same of the place the pilot selected: waits for Wikipedia, as <see cref="ForSelected"/> does.</summary>
    public string EnglishIntroductionOfSelected(ListedPlace place)
    {
        FetchSelected(place);
        return EnglishIntroductionOf(place);
    }

    private void FetchSelected(ListedPlace place)
    {
        var guideBook = guide.CurrentGuideBook();
        if (place.Wikipedia == true && guideBook.IsOk())
        {
            FetchWholeText(place, new LatLon(guideBook.Lat!.Value, guideBook.Lon!.Value));
        }
    }

    /// <summary>
    /// An article to read on the toolbar panel: every section of it, or only the introduction and the history. Null when Wikipedia
    /// cannot be reached.
    /// </summary>
    public IReadOnlyList<ArticleSection>? ToRead(ArticleTitle article, bool isFull)
    {
        lock (fetching)
        {
            try
            {
                return isFull ? articles.FetchEverySection(article) : ShortText(article).Sections();
            }
            catch (ArticlesNotAvailableException problem)
            {
                LogOnce(problem);
                return null;
            }
        }
    }

    /// <summary>The picture above an article on the toolbar panel. Null when there is none, or when Wikipedia cannot be reached.</summary>
    public ArticlePicture? PictureOf(ArticleTitle article)
    {
        lock (fetching)
        {
            if (clock.Now < picturesAgainAt)
            {
                return null;
            }

            try
            {
                return articles.Picture(article);
            }
            catch (ArticlesNotAvailableException problem)
            {
                LogOnce(problem);
                picturesAgainAt = clock.Now + (problem.AskAgainAfter ?? TimeSpan.Zero);
                return null;
            }
        }
    }

    private ArticleText ShortText(ArticleTitle article) =>
        articles.Saved(article) is { IsWhole: true } saved ? saved : articles.FetchWithHistory(article);

    private void FetchWholeText(ListedPlace place, LatLon here)
    {
        lock (fetching)
        {
            FindArticles(here, [place], Math.Max(LookForArticlesNm, (place.DistNm ?? 0) + BeyondSelectedPlaceNm));
            if (known.GetValueOrDefault(KeyOf(place)) is not { Article: not null } entry || entry.Text?.IsWhole == true)
            {
                return;
            }

            try
            {
                FetchWithHistory(entry);
            }
            catch (ArticlesNotAvailableException problem)
            {
                LogOnce(problem);
            }
        }
    }

    /// <param name="heading">What stands before each text; only the name when it is not given.</param>
    private string TextsOf(
        IEnumerable<ListedPlace> wanted, int most = MostPlacesPerQuestion, Func<ArticleText, string>? text = null, Func<ListedPlace, string>? heading = null)
    {
        text ??= article => article.ForTheGuide();
        heading ??= place => place.Name;
        var chosen = wanted
            .Select(place => (Place: place, Text: known.GetValueOrDefault(KeyOf(place))?.Text is { } article ? text(article) : ""))
            .Where(entry => entry.Text.Length > 0)
            .Take(most)
            .ToList();
        Sent = [.. chosen.Select(entry => entry.Place)];
        var headed = chosen.Select(entry => (Heading: heading(entry.Place), entry.Text)).ToList();
        log.Detail($"Wikipedia: {chosen.Count} text(s) for this question");
        if (chosen.Count > 0)
        {
            log.Conversation($"Wikipedia texts for this question: {string.Join(", ", headed.Select(entry => entry.Heading))}");
        }

        return string.Join("\n\n", headed.Select(entry => $"{entry.Heading}: {entry.Text}"));
    }

    // ----- in the background
    /// <summary>Fetches the next texts, if any are missing, and says how long to wait before the next call.</summary>
    public TimeSpan Step()
    {
        if (!settings.Current.TalksItself())
        {
            return WhenIdle;                                         // Claude Desktop does not get these texts
        }

        try
        {
            var hasFetched = CollectFor(guide.CurrentGuideBook()) || FetchRegion();
            lastProblem = "";
            return hasFetched ? BetweenRequests : WhenIdle;
        }
        catch (Exception problem)
        {
            LogOnce(problem);
            var askedToWait = (problem as ArticlesNotAvailableException)?.AskAgainAfter ?? TimeSpan.Zero;
            return askedToWait > AfterAProblem ? askedToWait : AfterAProblem;
        }
    }

    /// <returns>False when there was nothing to fetch.</returns>
    private bool CollectFor(GuideBook guideBook)
    {
        if (!guideBook.IsOk())
        {
            return false;
        }

        var bestFirst = waitingForStory.Concat(FactPicker.BestFirst(guideBook)).DistinctBy(KeyOf).ToList();
        lock (fetching)
        {
            FindArticles(new LatLon(guideBook.Lat!.Value, guideBook.Lon!.Value), bestFirst, LookForArticlesNm);
            return FetchNext(bestFirst);
        }
    }

    /// <summary>For the stories about a region, which only come when it is quiet: so after the texts of the places.</summary>
    /// <returns>False when there was nothing to fetch.</returns>
    private bool FetchRegion()
    {
        if (guide.RegionToFetch() is not { } article)
        {
            return false;
        }

        lock (fetching)
        {
            guide.RememberArticle(article, articles.FetchEverySection(article));
        }

        return true;
    }

    /// <summary>Looks up the article of each new place, with the text that is already on the disk.</summary>
    private void FindArticles(LatLon here, IReadOnlyList<ListedPlace> bestFirst, double withinNm)
    {
        var newPlaces = bestFirst.Where(place => !known.ContainsKey(KeyOf(place)) && place.DistNm <= withinNm).ToList();
        if (newPlaces.Count == 0)
        {
            return;
        }

        var found = places.ArticlesOf(newPlaces, EarthMath.BoxAround([here], withinNm));
        foreach (var place in newPlaces)
        {
            var article = ArticleOf(place, found, here);
            known[KeyOf(place)] = new KnownPlace(place, article, article is null ? null : articles.Saved(article));
        }

        var added = newPlaces.Select(place => known[KeyOf(place)]).ToList();
        log.Detail($"Wikipedia: {added.Count} new place(s): {added.Count(entry => entry.Text is not null)} with a text on the disk, "
            + $"{added.Count(entry => entry.Article is not null && entry.Text is null)} to fetch, {added.Count(entry => entry.Article is null)} without an article");
    }

    /// <summary>By Wikidata number, in English when there is a choice; else the closest one with this title, because names are not unique.</summary>
    private static ArticleTitle? ArticleOf(ListedPlace place, IReadOnlyList<Place> found, LatLon here)
    {
        var article = found
            .Where(candidate => place.Wikidata is not null && candidate.Wikidata == place.Wikidata)
            .OrderBy(candidate => candidate.Language != LocalName.English)
            .ThenBy(candidate => candidate.Name, StringComparer.Ordinal)
            .FirstOrDefault();
        article ??= found
            .Where(candidate => candidate.Name == place.Name && (place.Wikidata is null || candidate.Wikidata is null))
            .MinBy(candidate => EarthMath.DistanceNm(here, candidate.Points[0]));
        return article is null ? null : new ArticleTitle(article.Language ?? LocalName.English, article.Name);
    }

    /// <summary>
    /// One request: the text of a story that waits, then the missing introductions, many at once, and then the history of the most likely
    /// places, one by one.
    /// </summary>
    /// <returns>False when nothing is missing.</returns>
    private bool FetchNext(IReadOnlyList<ListedPlace> bestFirst)
    {
        var keys = bestFirst.Select(KeyOf);
        var withArticle = (namedByPilot is { } named ? keys.Prepend(named).Distinct() : keys).Select(key => known.GetValueOrDefault(key)).OfType<KnownPlace>().Where(entry => entry.Article is not null).ToList();
        var missing = withArticle.Where(entry => entry.Text is null).ToList();
        if (missing.FirstOrDefault(entry => waitingForStory.Any(place => KeyOf(place) == KeyOf(entry.Place))) is { } forStory)
        {
            FetchWithHistory(forStory);                              // all of it takes as long as its introduction alone
            return true;
        }

        if (missing.Count > 0)
        {
            FetchIntroductions(missing);
            return true;
        }

        if (withArticle.Take(PlacesWithHistory).FirstOrDefault(entry => !entry.Text!.IsWhole) is not { } next)
        {
            return false;
        }

        FetchWithHistory(next);
        return true;
    }

    private void FetchWithHistory(KnownPlace entry) =>
        known[KeyOf(entry.Place)] = entry with { Text = articles.FetchWithHistory(entry.Article!) };

    private void FetchIntroductions(List<KnownPlace> missing)
    {
        var language = missing[0].Article!.Language;
        var batch = missing.Where(entry => entry.Article!.Language == language).DistinctBy(entry => entry.Article).Take(articles.MostTitlesAtOnce).ToList();
        var texts = articles.FetchIntroductions(language, [.. batch.Select(entry => entry.Article!.Title)]);
        foreach (var entry in batch.Where(entry => texts.ContainsKey(entry.Article!)))
        {
            known[KeyOf(entry.Place)] = entry with { Text = texts[entry.Article!] };
        }

        log.Detail($"Wikipedia: {texts.Count} introduction(s) fetched");
    }

    private void LogOnce(Exception problem)
    {
        if (problem.Message != lastProblem)
        {
            log.Write($"Wikipedia texts: {problem.Message}");
            lastProblem = problem.Message;
        }

        log.Failure("Wikipedia texts", problem);
    }

    private static string KeyOf(ListedPlace place) => place.Wikidata ?? place.Name;

    /// <param name="Article">Null: Wikipedia's local data has no article for it after all.</param>
    /// <param name="Text">Null: not fetched yet.</param>
    private sealed record KnownPlace(ListedPlace Place, ArticleTitle? Article, ArticleText? Text);
}
