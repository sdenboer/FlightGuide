namespace FlightGuide.Core.Services.Filters;

/// <summary>Everything the tour window of the page shows.</summary>
public sealed record FilterListing(
    IReadOnlyList<ListedMapFilter> Map,
    IReadOnlyList<ListedWikipediaFilter> Wiki,
    string Tour,
    IReadOnlyList<ListedTour> Tours,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Ticks,
    string Fame,
    IReadOnlyList<ListedFameStep> FameSteps,
    string? Problem = null,
    string ExtraFocus = "");

public sealed record ListedMapFilter(string Id, string Label, string Group, IReadOnlyList<string> Tags);

public sealed record ListedWikipediaFilter(string Id, string Label, IReadOnlyList<string> Types);

/// <summary>A tour: <paramref name="Mine"/> is set (true) for the ones you made, <paramref name="Fits"/> when it has kinds of places of its own.</summary>
public sealed record ListedTour(string Id, string Label, string Focus, bool? Mine = null, bool? Fits = null);

public sealed record ListedFameStep(string Id, string Label, double MinimumScore, bool MapWithoutArticle);
