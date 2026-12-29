using System.Globalization;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Builds.Fame;

/// <summary>Says which places went to another step of the Fame button. Only to read: it stops nothing.</summary>
internal sealed class FameComparison(FameRules rules, Action<string> report)
{
    private const int MovedToShow = 50;

    /// <param name="before">The scores to compare with, by Wikidata number.</param>
    public void Show(IEnumerable<ScoredArticle> articles, IReadOnlyDictionary<string, double> before, string comparedWith)
    {
        if (before.Count == 0)
        {
            return;
        }

        var compared = articles.Where(article => article.Wikidata is not null && before.ContainsKey(article.Wikidata)).ToList();
        var moved = compared.Where(article => StepOf(article.Score) != StepOf(before[article.Wikidata!])).OrderByDescending(article => article.Views).ToList();
        report($"compared with {comparedWith}: {moved.Count:N0} of {compared.Count:N0} places changed step");
        foreach (var article in moved.Take(MovedToShow))
        {
            report($"  {article.Title}: {StepOf(before[article.Wikidata!])} to {StepOf(article.Score)}");
        }
    }

    /// <summary>Wikidata number and score of each line of a csv file. Titles may have commas and quotes, so the columns are counted from the end.</summary>
    public static Dictionary<string, double> ReadReference(string? path)
    {
        const int ScoreFromTheEnd = 5;                                 // score, theme_score, tours, atlas_obscura, ordinary_town
        return !File.Exists(path) ? [] : File.ReadLines(path).Skip(1).Select(line => line.Split(',')).Where(cells => cells.Length > ScoreFromTheEnd)
            .DistinctBy(cells => cells[0])
            .ToDictionary(cells => cells[0], cells => double.Parse(cells[^ScoreFromTheEnd], CultureInfo.InvariantCulture));
    }

    private string StepOf(double score) =>
        score >= rules.MinimumScore.Famous ? "Famous"
        : score >= rules.MinimumScore.National ? "National"
        : score >= rules.MinimumScore.Local ? "Local"
        : "below Local";
}
