using System.Reflection;
using System.Text.Json;
using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Data;

/// <summary>The filters, tours and Fame steps, read from the JSON that is part of the exe.</summary>
internal static class FilterCatalogFile
{
    private const string ResourceName = "FlightGuide.Data.filter-catalog.json";

    private sealed record Contents(
        IReadOnlyList<MapFilter> MapFilters,
        IReadOnlyList<WikipediaFilter> WikipediaFilters,
        IReadOnlyList<TourPreset> Tours,
        IReadOnlyList<Step> FameSteps,
        string DefaultTour,
        string DefaultFame);

    /// <summary>A Fame step without its scores: those are in fame.json, under the same id.</summary>
    private sealed record Step(string Id, string Label, bool MapWithoutArticle);

    /// <summary>
    /// "Articles without a type" would let in small hamlets and clubs whatever the tour, so the preset tours leave them out
    /// (you can still tick them in a tour of your own).
    /// </summary>
    public static FilterCatalog Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)!;
        var contents = JsonSerializer.Deserialize<Contents>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        return new FilterCatalog(
            contents.MapFilters, contents.WikipediaFilters, [.. contents.Tours.Select(WithoutUntypedArticles)], WithScores(contents.FameSteps, FameFile.Load()),
            contents.DefaultTour, contents.DefaultFame);
    }

    private static List<FameLevel> WithScores(IReadOnlyList<Step> steps, FameRules rules)
    {
        var minimums = new Dictionary<string, double>
        {
            ["everything"] = rules.MinimumScore.Everything, ["local"] = rules.MinimumScore.Local,
            ["national"] = rules.MinimumScore.National, ["famous"] = rules.MinimumScore.Famous,
        };
        double OneLower(double minimum) => minimums.Values.Where(other => other < minimum).DefaultIfEmpty(minimum).Max();
        return [.. steps.Select(step => new FameLevel(
            step.Id, step.Label, minimums[step.Id], rules.OneStepLowerForTour ? OneLower(minimums[step.Id]) : minimums[step.Id], step.MapWithoutArticle))];
    }

    private static TourPreset WithoutUntypedArticles(TourPreset tour) =>
        tour with { WikipediaFilters = [.. tour.WikipediaFilters.Where(id => id != FilterCatalog.OtherArticles)] };
}
