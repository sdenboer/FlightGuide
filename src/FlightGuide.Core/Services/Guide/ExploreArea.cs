using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Filters;

namespace FlightGuide.Core.Services.Guide;

/// <summary>
/// The places of your ticked filters in the part of the map you are looking at, to explore by scrolling: castles, churches,
/// battlefields, and the Wikipedia landmarks and events that the guide book only uses for fame. Only for the map: nothing here goes
/// into the guide book until you pick it. Towns, roads, rivers and big areas are left out (the map's tiles already show them).
/// </summary>
internal sealed class ExploreArea(IPlaceStore places, ISelectedFilters filterChoices, FameRules rules)
{
    /// <summary>Zoomed out further than this there is nothing: a whole country of churches is no help, and slow.</summary>
    public const int LeastZoom = 8;

    /// <summary>From here on places a step less famous than yours show too.</summary>
    private const int CloseZoom = 13;

    /// <summary>From here on your own Fame step counts; further out it takes more.</summary>
    private const int YourStepZoom = 11;

    /// <summary>From here on the top step is enough; further out a place must be this many times as famous.</summary>
    private const int TopStepZoom = 9;
    private const int TimesTopStepFarOut = 2;

    /// <summary>The same name within about half a nautical mile is the same place.</summary>
    private const int SamePlaceDecimals = 2;

    /// <summary>At most this many markers, the best known first.</summary>
    public const int MostMarkers = 200;

    /// <summary>Wikipedia types that are no single sight: towns (on the tiles already), regions, rivers.</summary>
    private static readonly HashSet<string> NotASight =
        ["Wikipedia city", "Wikipedia adm1st", "Wikipedia adm2nd", "Wikipedia adm3rd", "Wikipedia country", "Wikipedia state", "Wikipedia river"];

    /// <summary>
    /// The map filters that hold everyday things, not sights, even when a tour ticks them: towns and villages, lines across the land,
    /// and big areas whose one point says nothing.
    /// </summary>
    private static readonly HashSet<string> EverydayMapFilters =
    [
        "towns", "villages", "hamlets", "districts", "localities", "farms", "islands", "islets", "roads", "railways", "power_lines",
        "ferries", "cableways", "rivers", "canals", "lakes", "ponds", "reservoirs", "forests", "heaths", "parks", "protected", "military",
        "campsites", "ski", "golf", "wind_farms",
    ];

    /// <summary>
    /// How famous a place must be at this zoom, by the Fame steps (<paramref name="steps"/>, least famous first):
    /// zoomed in close (13 and up) the step below yours; at 11 and 12 yours; at 9 and 10 at least the top step (Famous); at 8 at
    /// least twice that. Without steps, yours.
    /// </summary>
    public static FameThreshold BarAt(int zoom, FameThreshold yours, IReadOnlyList<FameThreshold>? steps)
    {
        var ordered = (steps ?? [yours]).OrderBy(step => step.MinimumScore).ToList();
        if (zoom >= CloseZoom)
        {
            return ordered.LastOrDefault(step => step.MinimumScore < yours.MinimumScore) is { } looser
                ? looser with { MapWithoutArticle = looser.MapWithoutArticle || yours.MapWithoutArticle }
                : yours;
        }

        if (zoom >= YourStepZoom)
        {
            return yours;
        }

        var times = zoom >= TopStepZoom ? 1 : TimesTopStepFarOut;
        var top = ordered[^1];
        return new FameThreshold(
            Math.Max(yours.MinimumScore, top.MinimumScore * times), Math.Max(yours.TourMinimumScore, top.TourMinimumScore * times), MapWithoutArticle: false);
    }

    public IReadOnlyList<MapMarker> Find(MapBox box, int zoom, PlacesLeftOut hidden)
    {
        if (zoom < LeastZoom)
        {
            return [];
        }

        var filters = filterChoices.Current;
        var bar = BarAt(zoom, filters.Fame, filters.Steps);
        var fame = new FameFilter(filters with { Fame = bar }, rules);
        var articles = places.ScoredPlacesIn(box, bar.MinimumScore, filters.Tags is null ? double.MaxValue : bar.TourMinimumScore).Where(fame.Passes).ToList();

        var found = MapPlaces(box, filters.SwitchedOn, bar.MapWithoutArticle, BestByWikidata(articles), fame);
        var onTheMap = found.Select(entry => entry.Wikidata).OfType<string>().ToHashSet();
        found.AddRange(articles
            .Where(article => IsSomethingToSee(article, filters.SwitchedOn, fame) && (article.Wikidata is null || onTheMap.Add(article.Wikidata)))
            .Select(article => new Found(MarkerOf(article, article), fame.ScoreOf(article), article.Wikidata)));

        return [.. found
            .OrderByDescending(entry => entry.Fame).ThenBy(entry => entry.Marker.Name, StringComparer.Ordinal)
            .Select(entry => entry.Marker)
            .Where(marker => !hidden.Contains(marker))
            .DistinctBy(marker => (PlaceNames.Simplify(marker.Name), Math.Round(marker.Lat, SamePlaceDecimals), Math.Round(marker.Lon, SamePlaceDecimals)))
            .Take(MostMarkers)];
    }

    /// <param name="Wikidata">The number of the article it has, or is.</param>
    private sealed record Found(MapMarker Marker, double Fame, string? Wikidata);

    /// <summary>The places of the ticked map filters; those without an article only when the Fame step allows that.</summary>
    private List<Found> MapPlaces(
        MapBox box, IReadOnlySet<string> switchedOn, bool alsoWithoutArticle, Dictionary<string, Place> articleByWikidata, FameFilter fame)
    {
        var mapFilters = switchedOn.Where(id => !id.StartsWith(FilterCatalog.WikipediaPrefix, StringComparison.Ordinal) && !EverydayMapFilters.Contains(id)).ToHashSet();
        var found = new List<Found>();
        if (mapFilters.Count == 0)
        {
            return found;
        }

        foreach (var place in places.MapPlacesIn(box, mapFilters).Where(place => place.Filter is not null && mapFilters.Contains(place.Filter)))
        {
            var article = place.Wikidata is { } number ? articleByWikidata.GetValueOrDefault(number) : null;
            if (article is not null || alsoWithoutArticle)
            {
                found.Add(new Found(MarkerOf(place, article), article is null ? 0 : fame.ScoreOf(article), article?.Wikidata));
            }
        }

        return found;
    }

    private static Dictionary<string, Place> BestByWikidata(IEnumerable<Place> articles) =>
        articles.Where(article => article.Wikidata is not null)
            .GroupBy(article => article.Wikidata!)
            .ToDictionary(same => same.Key, same => same.MaxBy(article => article.Score)!);

    /// <summary>
    /// An article that may get a marker of its own: it fits the tour (a castle, a battle where there is nothing left to see) or a
    /// ticked Wikipedia filter, and is something to see.
    /// </summary>
    private static bool IsSomethingToSee(Place article, IReadOnlySet<string> switchedOn, FameFilter fame)
    {
        var isTicked = article.Filter is { } filter && switchedOn.Contains(filter);
        return (isTicked || fame.Fits(article)) && fame.MayStandAlone(article) && article.Kind != PlaceKind.Town && !NotASight.Contains(article.Type);
    }

    private static MapMarker MarkerOf(Place place, Place? article)
    {
        var spot = Middle(place.Points).Rounded();
        return new MapMarker(
            place.Name, place.Type, MarkerLists.Explore, place.Filter, article is not null || place.HasWikipediaArticle,
            spot.Latitude, spot.Longitude, place.Id, article?.Description, article?.Year, article?.Wikidata,
            article?.WikipediaLink ?? place.WikipediaLink);
    }

    /// <summary>The middle of a point, a line or an outline: a castle drawn as its walls gets one marker in the middle.</summary>
    private static LatLon Middle(IReadOnlyList<LatLon> points) =>
        points.Count == 1 ? points[0] : new LatLon(points.Average(point => point.Latitude), points.Average(point => point.Longitude));
}
