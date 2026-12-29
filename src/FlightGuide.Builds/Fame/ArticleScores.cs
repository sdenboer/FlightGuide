using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Builds.Fame;

/// <summary>Works out the kind, the scores and the tours of every article, once its views and Wikidata's answers are known.</summary>
internal sealed class ArticleScores(
    FameRules rules, IReadOnlyDictionary<string, WikidataItem> items, IReadOnlyDictionary<string, IReadOnlyList<string>> parents)
{
    private readonly PlaceKinds kinds = new(rules, parents);
    private readonly PastKinds pastKinds = new(rules.Past);

    public void WorkOut(IReadOnlyCollection<ScoredArticle> articles)
    {
        var read = articles.Where(article => article.Views >= rules.LeastViews).ToList();
        foreach (var article in articles.Where(article => article.Views < rules.LeastViews))
        {
            SetKindOfHardlyRead(article);
        }

        foreach (var article in read)
        {
            var item = items[article.Wikidata!];
            article.Population = item.Population;
            article.WorldHeritage = item.WorldHeritage;
            article.Kind = kinds.KindOf(item.Kinds, item.WorldHeritage, article.WikipediaType);
            article.Past = pastKinds.KindOf(article, item.Kinds, kinds.WithBroaderKinds(item.Kinds));
        }

        kinds.JoinHeritageTowns(read);
        var around = new ViewsAround(
            articles.Where(article => rules.Boost.WikipediaTypes.Contains(article.WikipediaType)).Select(article => (article.Where, article.Views)), rules.Boost);
        foreach (var article in read)
        {
            Score(article, around);
        }
    }

    /// <summary>Hardly read, so not asked about. A town like that is ordinary; of anything else we do not know what it is.</summary>
    private void SetKindOfHardlyRead(ScoredArticle article)
    {
        var isTown = rules.KindWithoutWikidata.GetValueOrDefault(article.WikipediaType) == PlaceKind.Town;
        article.Kind = isTown ? PlaceKind.Town : null;
        article.OrdinaryTown = isTown;
    }

    private void Score(ScoredArticle article, ViewsAround around)
    {
        var own = items[article.Wikidata!].Kinds;
        var kind = article.Kind!;
        article.Tours = kinds.TagsOf(own, kind, article.OnAtlasObscura);
        article.OrdinaryTown = FameScore.IsOrdinaryTown(kind, article.Views, article.Population, rules.Town);
        if (rules.CountsAs[kind] == 0 && article.Tours.Count == 0)
        {
            return;                                                    // no score, whatever is around it
        }

        var boost = FameScore.Boost(kind, kind == PlaceKind.Town ? rules.Boost.TypicalViews : around.At(article.Where), rules.Boost);
        article.Score = FameScore.Score(kind, article.Views, article.Population, boost, rules);
        var fitsByKind = article.Tours.Any(tour => tour != PlaceKind.CuriositiesTag);
        if (fitsByKind)
        {
            article.TourScore = Math.Max(article.Score, FameScore.TourScore(kind, article.Views, boost, kinds.IsEvent(own, kind), rules));
        }
        else if (article.Tours.Count > 0)
        {
            article.TourScore = article.Score;
        }
    }
}
