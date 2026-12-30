namespace FlightGuide.Core.Domain.Filters;

/// <summary>How well known a place must be to get into the guide book.</summary>
/// <param name="MinimumScore">At least this score.</param>
/// <param name="TourMinimumScore">For a place that fits the tour: the minimum of one step lower.</param>
/// <param name="MapWithoutArticle">Map places without a Wikipedia article count too.</param>
public sealed record FameThreshold(double MinimumScore, double TourMinimumScore, bool MapWithoutArticle);

/// <summary>
/// The ticks of the tour you picked, with what the guide focuses on and how famous a place must be. Steps: every Fame step of
/// the catalog (Everything, Local, National, Famous), least famous first, so the map can go one step looser or stricter than yours.
/// Tags: the kinds of places that belong to the tour ("history"); Sightseeing and your own tours have none.
/// </summary>
public sealed record ActiveFilters(IReadOnlyDictionary<string, bool> Ticks, string TourFocus, FameThreshold Fame, IReadOnlyList<FameThreshold>? Steps = null, IReadOnlyList<string>? Tags = null)
{
    /// <summary>The ids of the filters that are switched on.</summary>
    public IReadOnlySet<string> SwitchedOn => Ticks.Where(tick => tick.Value).Select(tick => tick.Key).ToHashSet();

    public bool IsOn(string filterId) => Ticks.GetValueOrDefault(filterId);

    /// <summary>A place of an unknown filter is kept, as are those of filters that are on.</summary>
    public bool Keeps(string? filterId) => filterId is null || !Ticks.TryGetValue(filterId, out var on) || on;
}
