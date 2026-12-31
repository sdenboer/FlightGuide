using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>What the search for places along the flight plan depends on.</summary>
/// <param name="LeastTourScore">For what fits the tour.</param>
internal sealed record RouteQuestion(FlightRoute Route, double CorridorNm, double LeastScore, double LeastTourScore);

/// <summary>An article close to the line of the flight plan, and how far along it.</summary>
internal sealed record PlaceOnRoute(Place Article, double AlongNm);

/// <summary>
/// The list "Along GPS route": the flight plan is cut into equal sections, and each section shows its best places. So a big city does not
/// take the whole list, and the places stay the same while you fly.
/// </summary>
internal sealed class RoutePlaces
{
    public const double LeastCorridorNm = 1;
    public const double MostCorridorNm = 20;
    public const int LeastSections = 1;
    public const int MostSections = 20;
    public const int LeastPerSection = 1;
    public const int MostPerSection = 10;

    private FlightRoute? route;
    private int? next;
    private RouteQuestion? answered;
    private IReadOnlyList<Place> articles = [];
    private Dictionary<string, double> alongNm = [];               // by the id of the article

    /// <summary>The points of the flight plan, in order.</summary>
    public IReadOnlyList<LatLon> Points { get; private set; } = [];

    /// <param name="nextPoint">The place in the points of the one you fly to, or null when it is not known.</param>
    public void Follow(IReadOnlyList<LatLon> points, int? nextPoint)
    {
        next = nextPoint;
        if (points.SequenceEqual(Points))
        {
            return;                                                // the panel tells the same plan every few seconds
        }

        Points = points;
        var newRoute = new FlightRoute(points);
        route = newRoute.LengthNm > 0 ? newRoute : null;
    }

    public void Forget() => Follow([], null);

    /// <summary>What to search for, or null when there is no flight plan or the answer is already here.</summary>
    public RouteQuestion? ToSearch(FameFilter fame, GuideSettings settings)
    {
        if (route is null)
        {
            return null;
        }

        var least = AtLeastLocal(fame).Filters.Fame;
        var question = new RouteQuestion(
            route, Math.Clamp(settings.RouteCorridorNm, LeastCorridorNm, MostCorridorNm), least.MinimumScore,
            fame.Filters.Tags is null ? double.MaxValue : least.TourMinimumScore);
        return question == answered ? null : question;
    }

    public void Remember(RouteQuestion question, IReadOnlyList<PlaceOnRoute> found)
    {
        answered = question;
        articles = [.. found.Select(place => place.Article)];
        alongNm = found.ToDictionary(place => place.Article.Id, place => place.AlongNm);
    }

    /// <summary>The picks that are still ahead, in the order you pass them.</summary>
    /// <param name="listed">The simple names of what the lists around the plane show now: a place is not in two lists.</param>
    public IReadOnlyList<FarSight> Ahead(FlightReading plane, FameFilter fame, PlacesLeftOut hidden, IReadOnlySet<string> listed, GuideSettings settings)
    {
        if (route is null || answered?.Route != route)
        {
            return [];
        }

        var progressNm = route.ProgressNm(plane.Position, next);
        return
        [
            .. Best(route, AtLeastLocal(fame), hidden, settings)
                .Where(place => alongNm[place.Id] >= progressNm && !listed.Contains(PlaceNames.Simplify(place.Name)))
                .OrderBy(place => alongNm[place.Id])
                .Select(place => Recommendations.ForPage(place, plane.See(place.Points[0]), fame.Fits(place))),
        ];
    }

    /// <summary>The highest scores of every section of the whole route, also of what you have passed: else the picks would change on the way.</summary>
    private List<Place> Best(FlightRoute whole, FameFilter fame, PlacesLeftOut hidden, GuideSettings settings)
    {
        var perSection = Math.Clamp(settings.RoutePlacesPerSection, LeastPerSection, MostPerSection);
        var picked = new int[Math.Clamp(settings.RouteSections, LeastSections, MostSections)];
        var known = new HashSet<string>();
        var best = new List<Place>();
        foreach (var place in fame.BestFirst(articles.Where(article => fame.IsWorthVisiting(article) && !hidden.Contains(article))))
        {
            var isNew = known.Add(PlaceNames.Simplify(place.Name)) & (place.Wikidata is null || known.Add(place.Wikidata));
            var section = Math.Min((int)(alongNm[place.Id] / whole.LengthNm * picked.Length), picked.Length - 1);
            if (isNew && picked[section] < perSection)
            {
                picked[section]++;
                best.Add(place);
            }
        }

        return best;
    }

    /// <summary>A quiet section would fill up with places nobody has heard of.</summary>
    private static FameFilter AtLeastLocal(FameFilter fame)
    {
        var local = fame.Rules.MinimumScore.Local;
        var step = fame.Filters.Fame;
        var raised = step with { MinimumScore = Math.Max(step.MinimumScore, local), TourMinimumScore = Math.Max(step.TourMinimumScore, local) };
        return new FameFilter(fame.Filters with { Fame = raised }, fame.Rules);
    }
}
