using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Builds.Fame;

/// <summary>
/// Which kind of place an article is (a sight, a town, a company) and which tours it fits, from its own Wikidata kinds and the
/// tree of broader kinds above them (<paramref name="parents"/>: "subclass of", one step up).
/// </summary>
internal sealed class PlaceKinds(FameRules rules, IReadOnlyDictionary<string, IReadOnlyList<string>> parents)
{
    private readonly Dictionary<string, int?> nearestOf = [];          // Wikidata kind to the row in rules.Kinds
    private readonly Dictionary<string, IReadOnlySet<string>> closeKindsOf = [];

    public string KindOf(IReadOnlyList<string> own, bool worldHeritage, string wikipediaType)
    {
        var kind = own.Count == 0
            ? rules.KindWithoutWikidata.GetValueOrDefault(wikipediaType, PlaceKind.No)
            : own.Select(NearestRow).Min() is { } row ? rules.Kinds[row].Name : PlaceKind.No;
        var isNoSight = kind is PlaceKind.Area or PlaceKind.No or PlaceKind.Hospital or PlaceKind.Prison;
        return worldHeritage && isNoSight ? PlaceKind.Sight : kind;
    }

    public IReadOnlyList<string> TagsOf(IReadOnlyList<string> own, string kind, bool onAtlasObscura)
    {
        if (kind is PlaceKind.Hospital or PlaceKind.Prison)
        {
            return [];
        }

        var close = CloseKinds(own);
        var isOutside = kind is PlaceKind.Area or PlaceKind.No && close.Overlaps(rules.NeverOnATour);
        var tags = isOutside ? [] : rules.TourKinds.Where(tour => close.Overlaps(tour.Wikidata)).Select(tour => tour.Name).ToList();
        if (onAtlasObscura && kind is not (PlaceKind.Town or PlaceKind.Area or PlaceKind.No))
        {
            tags.Add(PlaceKind.CuriositiesTag);
        }

        return tags;
    }

    public bool IsEvent(IReadOnlyList<string> own, string kind) =>
        kind is PlaceKind.Area or PlaceKind.No && CloseKinds(own).Overlaps(rules.EventKinds);

    /// <summary>These kinds and every broader kind above them.</summary>
    public IReadOnlySet<string> WithBroaderKinds(IReadOnlyList<string> own) =>
        own.SelectMany(kind => Climb(kind, rules.Climb.StepsToAKind)).SelectMany(level => level).ToHashSet();

    /// <summary>
    /// Kinderdijk and its windmills: a small town with a World Heritage sight of its name next to it is what people come to see. The
    /// town becomes the sight, with the views of both; the sight itself does not count twice.
    /// </summary>
    public void JoinHeritageTowns(IReadOnlyCollection<ScoredArticle> articles)
    {
        var box = rules.HeritageTown.WithinNm;
        var towns = articles
            .Where(article => article.Kind == PlaceKind.Town && article.Population < rules.HeritageTown.FewerPeopleThan)
            .ToLookup(article => (int)Math.Floor(article.Where.Latitude));
        foreach (var sight in articles.Where(article => article.WorldHeritage && article.Kind == PlaceKind.Sight).ToList())
        {
            var south = (int)Math.Floor(sight.Where.Latitude - (box / 60));
            var north = (int)Math.Floor(sight.Where.Latitude + (box / 60));
            var town = Enumerable.Range(south, north - south + 1).SelectMany(degree => towns[degree])
                .Where(candidate => candidate.Kind == PlaceKind.Town && candidate.Views > sight.Views
                    && sight.Title.StartsWith(candidate.Title + " ", StringComparison.OrdinalIgnoreCase)
                    && EarthMath.DistanceNm(candidate.Where, sight.Where) <= box)
                .MaxBy(candidate => candidate.Views);
            if (town is not null)
            {
                town.Kind = PlaceKind.Sight;
                town.Views += sight.Views;
                sight.Kind = PlaceKind.No;
            }
        }
    }

    /// <summary>The row in the table of kinds nearest above this Wikidata kind; on a tie the first row. Null when there is none.</summary>
    private int? NearestRow(string wikidataKind)
    {
        if (!nearestOf.TryGetValue(wikidataKind, out var nearest))
        {
            nearest = Climb(wikidataKind, rules.Climb.StepsToAKind)
                .Select(level => level.Min(RowOf))
                .FirstOrDefault(row => row is not null);
            nearestOf[wikidataKind] = nearest;
        }

        return nearest;
    }

    private int? RowOf(string wikidataKind)
    {
        for (var row = 0; row < rules.Kinds.Count; row++)
        {
            if (rules.Kinds[row].Wikidata.Contains(wikidataKind))
            {
                return row;
            }
        }

        return null;
    }

    private HashSet<string> CloseKinds(IReadOnlyList<string> own)
    {
        var all = new HashSet<string>();
        foreach (var kind in own)
        {
            if (!closeKindsOf.TryGetValue(kind, out var close))
            {
                closeKindsOf[kind] = close = Climb(kind, rules.Climb.StepsToATour).SelectMany(level => level).ToHashSet();
            }

            all.UnionWith(close);
        }

        return all;
    }

    /// <summary>The kind itself, then the kinds one step up, then two, each kind once.</summary>
    private IEnumerable<IReadOnlyList<string>> Climb(string from, int steps)
    {
        var seen = new HashSet<string> { from };
        IReadOnlyList<string> level = [from];
        for (var step = 0; level.Count > 0; step++)
        {
            yield return level;
            if (step == steps)
            {
                yield break;
            }

            level = [.. level.SelectMany(kind => parents.GetValueOrDefault(kind) ?? []).Where(seen.Add)];
        }
    }
}
