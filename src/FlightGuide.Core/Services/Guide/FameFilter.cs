using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Guide;

/// <summary>
/// What your tour and your Fame step make of a place: does it fit the tour, which of its two scores counts, and is that enough?
/// Always asked about the Wikipedia article: a map place goes by the article that is the same place.
/// </summary>
internal sealed class FameFilter(ActiveFilters filters, FameRules rules)
{
    private const string EventFilterPrefix = FilterCatalog.WikipediaPrefix + "ev_";

    public FameRules Rules => rules;

    public ActiveFilters Filters => filters;

    /// <summary>Does it have one of the tour's tags? Sightseeing and your own tours have none, so nothing fits those.</summary>
    public bool Fits(Place article) => filters.Tags is { } tags && article.Tours is { } own && own.Any(tags.Contains);

    /// <summary>The normal score, or the tour score when it fits the tour and that is higher.</summary>
    public double ScoreOf(Place article) => Fits(article) ? Math.Max(article.Score, article.TourScore) : article.Score;

    /// <summary>Well known enough for your Fame step? What fits the tour needs one step less, except by a tag that keeps the normal minimum.</summary>
    public bool Passes(Place article) => ScoreOf(article) >= MinimumFor(article, filters.Fame);

    /// <summary>Not well known enough, but it would be with the Fame button one step lower. Never at Everything, the lowest step.</summary>
    public bool PassesOneStepLower(Place article)
    {
        var steps = filters.Steps ?? [];
        var step = steps.ToList().IndexOf(filters.Fame);
        return step > 0 && !Passes(article) && ScoreOf(article) >= MinimumFor(article, steps[step - 1]);
    }

    /// <summary>
    /// Is it worth sending the pilot there? It has a score that passes your Fame step. Ordinary towns stay out, except world cities.
    /// </summary>
    public bool IsWorthVisiting(Place article) => ScoreOf(article) > 0 && Passes(article) && (!article.OrdinaryTown || IsWorldCity(article));

    /// <summary>Highest score first; of the same place in two languages (The Hague, Den Haag) the English article comes first.</summary>
    public IOrderedEnumerable<Place> BestFirst(IEnumerable<Place> articles) => articles
        .OrderByDescending(ScoreOf)
        .ThenBy(article => article.Language != LocalName.English)
        .ThenBy(article => article.Name, StringComparer.Ordinal);

    /// <summary>The article with the highest score of each place, by the place's key.</summary>
    public Dictionary<string, Place> BestArticles(List<Place> places, SamePlaces samePlaces) => places
        .Where(place => place.Source == PlaceSource.Wikipedia)
        .GroupBy(samePlaces.KeyOf)
        .ToDictionary(same => same.Key, same => same.MaxBy(ScoreOf)!);

    /// <summary>The place with what its article tells about it.</summary>
    public ListedPlace Describe(Place? article, ListedPlace item) => article is null ? item : item with
    {
        Wikidata = article.Wikidata,
        About = article.Description,
        Year = article.Year,
        Fame = article.Score >= rules.MinimumScore.Famous ? "famous"
            : article.Score >= rules.MinimumScore.National ? "national"
            : article.Score >= rules.MinimumScore.Local ? "local" : null,
        FitsTour = Fits(article) ? true : null,
    };

    /// <summary>
    /// May this article be a place of its own, without a map place? What fits the tour always may. Otherwise its kind must be
    /// something to see, and its filter ticked; Wikipedia's broad types (landmark, building) say too little to go by a tick.
    /// An event needs its tick. Of an article hardly anyone reads the kind is not known: only one with a precise type counts then.
    /// </summary>
    public bool MayStandAlone(Place article)
    {
        if (Fits(article))
        {
            return true;
        }

        var isTicked = filters.Keeps(article.Filter);
        if (article.Filter?.StartsWith(EventFilterPrefix, StringComparison.Ordinal) == true)
        {
            return isTicked;
        }

        return article.Kind is null
            ? isTicked && !article.HasBroadType
            : rules.CountsAs.GetValueOrDefault(article.Kind) > 0 && (isTicked || article.HasBroadType);
    }

    /// <summary>An ordinary town so well known that it stays in the Recommendations (Amsterdam, Paris).</summary>
    private bool IsWorldCity(Place article) => article.OrdinaryTown && article.Score >= rules.Town.WorldCityScore;

    private double MinimumFor(Place article, FameThreshold step) =>
        article.Tours is { } own && filters.Tags is { } tags && own.Any(tag => tags.Contains(tag) && !rules.TourKindsAtNormalMinimum.Contains(tag))
            ? step.TourMinimumScore
            : step.MinimumScore;
}
