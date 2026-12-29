using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Builds.Fame;

/// <summary>
/// "fame": works out how famous every article of wiki.sqlite is (<see cref="FameScore"/>) and which tours it
/// fits, from its page views and what Wikidata says it is. It adds the columns views, kind, score, tour_score, tours,
/// ordinary_town and past. All of it happens in a copy, which only takes the place of the file when every question got an answer.
/// </summary>
/// <param name="checkPath">Scores to compare with at the end (fame-check.csv, beside this file); null or missing: only with the old file.</param>
internal sealed class FameUpdate(
    PageViews pageViews, WikidataFactsFile facts, FameRules rules, string wikiPath, string? checkPath, Action<string> report)
{
    public async Task RunAsync(CancellationToken cancel)
    {
        if (!File.Exists(wikiPath))
        {
            throw new FileNotFoundException("There is no Wikipedia data yet: build it first (wiki).", wikiPath);
        }

        var copy = wikiPath + ".new";
        File.Copy(wikiPath, copy, overwrite: true);
        try
        {
            await AddToAsync(copy, cancel);
            FileSwap.Replace(copy, wikiPath);
        }
        finally
        {
            File.Delete(copy);
        }
    }

    /// <summary>Adds the scores to this file, a copy or a new build that is not in use yet.</summary>
    public async Task AddToAsync(string path, CancellationToken cancel)
    {
        var started = DateTime.UtcNow;
        using var db = Database.OpenToChange(path);
        var articles = FameColumns.ReadArticles(db);
        await AddViewsAsync(articles, cancel);
        var scores = await AskWikidataAsync(articles.Where(article => article.Views >= rules.LeastViews).ToList(), cancel);

        report("working out the scores");
        scores.WorkOut(articles);
        var before = FameColumns.ReadScores(wikiPath, rules.LeastViews);
        FameColumns.Save(db, articles);

        var comparison = new FameComparison(rules, report);
        comparison.Show(articles, before, "the file before");
        comparison.Show(articles, FameComparison.ReadReference(checkPath), "fame-check.csv");
        report($"done: {articles.Count(article => article.Score > 0):N0} places have a score, in {(DateTime.UtcNow - started).TotalMinutes:N1} min");
    }

    private async Task AddViewsAsync(List<ScoredArticle> articles, CancellationToken cancel)
    {
        var views = await pageViews.OfAsync(articles.Select(article => article.Wikidata).OfType<string>().ToHashSet(), cancel);
        var yardstick = FameScore.YardstickFactor(views.Values, rules.Yardstick);
        foreach (var article in articles.Where(article => article.Wikidata is not null))
        {
            article.Views = views.GetValueOrDefault(article.Wikidata!) * yardstick;
        }

        var read = articles.Count(article => article.Views >= rules.LeastViews);
        report($"page views: {views.Count:N0} of {articles.Count:N0} articles have them, {read:N0} at least {rules.LeastViews:N0}; yardstick × {yardstick:N3}");
    }

    /// <summary>What Wikidata knows of the articles people read, the most read first.</summary>
    private async Task<ArticleScores> AskWikidataAsync(List<ScoredArticle> read, CancellationToken cancel)
    {
        var numbers = read.OrderByDescending(article => article.Views).Select(article => article.Wikidata!).Distinct().ToList();
        var (items, missingItems) = await facts.ItemsAsync(numbers, cancel);
        StopWhenIncomplete(missingItems);
        var kinds = numbers.SelectMany(number => items[number].Kinds).Distinct().Order(StringComparer.Ordinal);
        var (parents, missingParents) = await facts.ParentsAsync(kinds, rules.Climb.StepsToAKind, cancel);
        StopWhenIncomplete(missingParents);
        return new ArticleScores(rules, items, parents);
    }

    private static void StopWhenIncomplete(int missing)
    {
        if (missing > 0)
        {
            throw new InvalidOperationException(
                $"{missing:N0} Wikidata requests got no answer, so nothing was replaced. The answers so far are kept: run it again later to continue.");
        }
    }
}
