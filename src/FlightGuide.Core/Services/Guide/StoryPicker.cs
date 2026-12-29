using System.Globalization;
using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>
/// Picks what the guide speaks up about, by fixed rules: the same flight always gives the same stories at the same seconds. A place that
/// passes your Fame step, when the pause between places is over; after some quiet minutes, never less than that pause, the best one just
/// below it; and when nothing was said for even longer, a story from the area. It keeps quiet about a place when a much better one comes
/// past before the pause after it would be over.
/// </summary>
internal sealed class StoryPicker(ToldPlaces told, AreaStories areaStories)
{
    /// <summary>A place with this many times the score is worth waiting for.</summary>
    private const double MuchBetterTimes = 2;

    /// <summary>How closely the coming minutes are looked at. The guide can speak up about a place for at least half a minute.</summary>
    private const double LookAheadStepSeconds = 10;

    /// <summary>
    /// A story about the past takes about a minute with its opening and the wait for the AI, and the guide never breaks it off for a place
    /// that comes up.
    /// </summary>
    private const double LongStorySeconds = 90;

    private double? quietSince;                                // since the flight began, a story or an answer
    private double? lastGoodStory;
    private double? lastAnswer;

    /// <summary>Why the latest <see cref="Pick"/> gave this story, or none: for the log.</summary>
    public string Why { get; private set; } = "";

    /// <summary>What the guide should tell about now, or null for silence.</summary>
    /// <param name="around">Every map place and article the lookups found; an article gives the place its fame and its story.</param>
    public Story? Pick(FlightReading plane, Surroundings around, FameFilter fame, GuideSettings settings, double nowSeconds)
    {
        quietSince ??= nowSeconds;
        if (plane.OnGround)
        {
            Why = "silent, on the ground";
            return null;
        }

        var pauseSeconds = settings.SpeaksUpSeconds;
        var isPlaceDue = settings.SpeaksUp && IsOver(lastGoodStory, pauseSeconds) && IsOver(lastAnswer, pauseSeconds);
        var isAreaDue = settings.Stories && IsOver(quietSince, settings.StoryAfterSeconds);
        if (!isPlaceDue && !isAreaDue)
        {
            Why = "silent, the pause is not over yet";
            return null;
        }

        var untold = settings.SpeaksUp ? Untold([.. around.Places, .. around.StoryOutlines], around.StoryOutlines, fame, settings) : [];
        var reach = StoryReach.Of(settings.StoryDistance);
        var inReach = isPlaceDue ? InReach(plane, untold, reach, fame) : [];
        var good = inReach.Where(candidate => fame.Passes(candidate.Article)).ToList();
        if (good.Count > 0)
        {
            if (MuchBetterAhead(plane, untold, good[0].Score, reach, fame, pauseSeconds) is { } better)
            {
                Why = $"silent, {better.Article.Name} comes up and is better than {good[0].Item.Name}";
                return null;
            }

            Why = $"picked {Described(good[0])}";
            return new Story(BestOnes(good, fame), IsFiller: false);
        }

        var isFillerDue = IsOver(quietSince, Math.Max(settings.LesserKnownAfterSeconds, pauseSeconds));
        if (isFillerDue && inReach.FirstOrDefault(candidate => fame.PassesOneStepLower(candidate.Article)) is { } filler)
        {
            Why = $"picked the lesser-known {Described(filler)}";
            return new Story([filler.Item], IsFiller: true);
        }

        if (isAreaDue)
        {
            return PickAreaStory(plane, around, fame, settings, hasTimeForALongOne: !IsGoodOneAhead(plane, untold, reach, fame));
        }

        Why = inReach.Count == 0 ? "silent, no new place in reach" : "silent, no place in reach is famous enough";
        return null;

        bool IsOver(double? since, double seconds) => since is not { } start || nowSeconds - start >= seconds;
    }

    private Story? PickAreaStory(FlightReading plane, Surroundings around, FameFilter fame, GuideSettings settings, bool hasTimeForALongOne)
    {
        if (areaStories.ToFetch(around, plane.Position, settings) is { } awaited)
        {
            Why = $"silent, the article {awaited.Title} is still on its way";          // another story now would depend on how fast Wikipedia is
            return null;
        }

        if (areaStories.Next(around, plane.Position, settings, hasTimeForALongOne) is not var (article, chapter))
        {
            Why = "silent, there is no story left about this area";
            return null;
        }

        Why = $"picked the story {article.Name}, {chapter.Topic}";
        return new Story(
            [fame.Describe(article, new ListedPlace { Name = article.Name, Type = article.Type, Marker = MarkerOf(article, article) })], IsFiller: true, chapter,
            areaStories.OpeningOf(article, chapter, plane.Position));
    }

    private static string Described(Candidate candidate) =>
        string.Create(CultureInfo.InvariantCulture, $"{candidate.Item.Name} (score {candidate.Score:F1})");

    /// <summary>The best one, with the next best when that is Famous too.</summary>
    private static List<ListedPlace> BestOnes(List<Candidate> good, FameFilter fame)
    {
        var isSecondFamous = good.Count > 1 && good[1].Score >= fame.Rules.MinimumScore.Famous;
        return [.. good.Take(isSecondFamous ? 2 : 1).Select(candidate => candidate.Item)];
    }

    /// <summary>The guide is talking, or has just finished: a story, or an answer when there is none.</summary>
    public void Said(Story? story, double nowSeconds)
    {
        quietSince = nowSeconds;
        if (story is null)
        {
            lastAnswer = nowSeconds;
        }
        else if (!story.IsFiller)
        {
            lastGoodStory = nowSeconds;
        }
    }

    public void StartNewFlight() => (quietSince, lastGoodStory, lastAnswer) = (null, null, null);

    /// <summary>
    /// The place that you would miss by telling about another one now: it comes in reach within the pause, and is past when the pause is
    /// over. Null when there is none. It goes by flying straight on.
    /// </summary>
    private static UntoldPlace? MuchBetterAhead(
        FlightReading plane, List<UntoldPlace> untold, double score, StoryReach reach, FameFilter fame, double pauseSeconds)
    {
        var afterThePause = plane.After(pauseSeconds);
        return untold
            .Where(place => fame.ScoreOf(place.Article) >= score * MuchBetterTimes && SeeInReach(afterThePause, place, reach) is null)
            .FirstOrDefault(place => ComesInReach(plane, place, reach, pauseSeconds));
    }

    /// <summary>Would a long story talk through a place that passes your Fame step?</summary>
    private static bool IsGoodOneAhead(FlightReading plane, List<UntoldPlace> untold, StoryReach reach, FameFilter fame) =>
        untold.Any(place => fame.Passes(place.Article) && ComesInReach(plane, place, reach, LongStorySeconds + LookAheadStepSeconds));

    private static bool ComesInReach(FlightReading plane, UntoldPlace place, StoryReach reach, double withinSeconds)
    {
        for (var seconds = LookAheadStepSeconds; seconds < withinSeconds; seconds += LookAheadStepSeconds)
        {
            if (SeeInReach(plane.After(seconds), place, reach) is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The places with an article around you that you have not heard about, and did not hide. Ordinary towns count too, although the
    /// page does not show them.
    /// </summary>
    /// <param name="outlines">Which of them the page does not show. They tell how near an article's place is, and it keeps its own name.</param>
    private List<UntoldPlace> Untold(List<Place> found, IReadOnlyList<Place> outlines, FameFilter fame, GuideSettings settings)
    {
        var hidden = settings.Hidden();
        var notOnThePage = outlines.ToHashSet();
        var samePlaces = new SamePlaces(found);
        var onMap = found.Where(place => place.Source == PlaceSource.Map).ToLookup(samePlaces.KeyOf);
        var untold = new List<UntoldPlace>();
        var places = found
            .Where(place => place.Source == PlaceSource.Wikipedia && fame.ScoreOf(place) > 0)
            .GroupBy(article => article.Wikidata ?? PlaceNames.Simplify(article.Name));
        foreach (var same in places)
        {
            var article = fame.BestFirst(same).First();
            var shapes = same.Select(samePlaces.KeyOf).Distinct().SelectMany(key => onMap[key]).ToList();
            var isHidden = shapes.Concat(same).Any(hidden.Contains);
            var isTold = shapes.Concat(same).Any(place => told.Contains(place.Name, article.Wikidata));
            if (!isHidden && !isTold)
            {
                var onThePage = shapes.Where(shape => !notOnThePage.Contains(shape)).OrderBy(shape => shape.Name, StringComparer.Ordinal).FirstOrDefault();
                untold.Add(new UntoldPlace(article, shapes, onThePage ?? article));
            }
        }

        return untold;
    }

    /// <summary>The ones you can hear about now, highest score first.</summary>
    private static List<Candidate> InReach(FlightReading plane, List<UntoldPlace> untold, StoryReach reach, FameFilter fame)
    {
        var candidates = new List<Candidate>();
        foreach (var place in untold)
        {
            if (SeeInReach(plane, place, reach) is not { } closest)
            {
                continue;
            }

            candidates.Add(new Candidate(place.Article, fame.ScoreOf(place.Article), fame.Describe(place.Article, new ListedPlace
            {
                Name = place.Shown.Name,
                Type = place.Shown.Type,
                DistNm = Math.Round(closest.DistanceNm, 1),
                Clock = closest.Clock,
                Side = closest.Side,
                Shapes = [.. place.All.Select(shape => shape.Points)],
                Marker = MarkerOf(place.Article, place.Shown),
            })));
        }

        return [.. candidates.OrderByDescending(candidate => candidate.Score).ThenBy(candidate => candidate.Item.Name, StringComparer.Ordinal)];
    }

    /// <param name="shown">What gives the place its name and its icon.</param>
    private static MapMarker MarkerOf(Place article, Place shown)
    {
        var spot = article.Points[0].Rounded();
        return new MapMarker(
            PlaceNames.WithoutNote(shown.Name), shown.Type, MarkerLists.Told, shown.Filter ?? article.Filter, Wikipedia: true, spot.Latitude, spot.Longitude,
            WikipediaLink: article.WikipediaLink);
    }

    /// <summary>
    /// How this plane sees the place, or null when it is too far away, hidden or behind it. The distance goes to the nearest point of the
    /// outline on the map, or to the article's spot.
    /// </summary>
    private static Sighting? SeeInReach(FlightReading plane, UntoldPlace place, StoryReach reach)
    {
        var closest = plane.SeeNearest(place.All.Select(shape => shape.Points));
        if (closest.DistanceNm > reach.FarthestNm(plane) || StoryReach.IsPassed(closest))
        {
            return null;
        }

        var spots = place.All.SelectMany(shape => shape.Points).Append(closest.Spot);
        return spots.Any(spot => StoryReach.StaysInView(plane, spot)) ? closest : null;
    }

    /// <param name="Shown">What gives the place its name and type: the place on the page, or else the article.</param>
    private sealed record UntoldPlace(Place Article, List<Place> Shapes, Place Shown)
    {
        /// <summary>Every shape on the map, and the article's spot.</summary>
        public IEnumerable<Place> All => Shapes.Append(Article);
    }

    private sealed record Candidate(Place Article, double Score, ListedPlace Item);
}
