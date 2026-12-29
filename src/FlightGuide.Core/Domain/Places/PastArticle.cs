using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Core.Domain.Places;

/// <summary>An article about something that happened long ago, or about a place that only has a past, such as a ghost town.</summary>
/// <param name="Kind">One of the constants here.</param>
/// <param name="Views">How often it was read in a year.</param>
public sealed record PastArticle(Place Article, string Kind, long Views)
{
    public const string Battle = "battle";
    public const string Event = "event";
    public const string PlaceWithAPast = "place with a past";

    /// <summary>More than half of these articles are about battles, so in a ring another event comes first.</summary>
    private static readonly string[] KindsInOrder = [Event, Battle, PlaceWithAPast];

    /// <summary>50, 100 and 200 km: something farther away only counts when there is nothing nearer.</summary>
    private static readonly double[] RingsNm = [27, 54, 108];

    public static double FarthestNm => RingsNm[^1];

    /// <summary>The nearest ring first; in a ring by kind, and then what is read most.</summary>
    public static IReadOnlyList<PastArticle> BestFirst(LatLon here, IEnumerable<PastArticle> articles) =>
    [
        .. articles
            .Select(entry => (Entry: entry, Ring: Array.FindIndex(RingsNm, ring => EarthMath.DistanceNm(here, entry.Where) <= ring)))
            .Where(found => found.Ring >= 0)
            .OrderBy(found => found.Ring)
            .ThenBy(found => Array.IndexOf(KindsInOrder, found.Entry.Kind))
            .ThenByDescending(found => found.Entry.Views)
            .ThenBy(found => found.Entry.Article.Name, StringComparer.Ordinal)
            .Select(found => found.Entry),
    ];

    /// <summary>Is this chapter a story about the past, and not one about a region?</summary>
    public static bool Has(RegionChapter chapter) => KindsInOrder.Contains(chapter.Topic);

    public LatLon Where => Article.Points[0];
}
