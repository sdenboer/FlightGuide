using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>A Wikipedia in memory, that remembers what it was asked.</summary>
internal sealed class FakeArticleTexts : IArticleTexts
{
    public Dictionary<ArticleTitle, ArticleText> OnDisk { get; } = [];

    /// <summary>The sections of an article, by its title; without them it has only an introduction.</summary>
    public Dictionary<string, IReadOnlyList<ArticleSection>> Sections { get; } = [];

    /// <summary>What was asked: "en: Utrecht, Deventer" for introductions, "en: Utrecht with history" for one article.</summary>
    public List<string> Asked { get; } = [];

    public ArticlesNotAvailableException? Failure { get; set; }

    public int MostTitlesAtOnce { get; set; } = 20;

    public ArticleText? Saved(ArticleTitle article) => OnDisk.GetValueOrDefault(article);

    public IReadOnlyDictionary<ArticleTitle, ArticleText> FetchIntroductions(string language, IReadOnlyList<string> titles)
    {
        Ask($"{language}: {string.Join(", ", titles)}");
        return titles.ToDictionary(title => new ArticleTitle(language, title), title => new ArticleText($"About {title}.", History: null));
    }

    public ArticleText FetchWithHistory(ArticleTitle article)
    {
        Ask($"{article.Language}: {article.Title} with history");
        return new ArticleText($"About {article.Title}.", $"Long ago in {article.Title}.", Rest: "");
    }

    public IReadOnlyList<ArticleSection> FetchEverySection(ArticleTitle article)
    {
        Ask($"{article.Language}: every section of {article.Title}");
        return Sections.GetValueOrDefault(article.Title) ?? [new ArticleSection("", 1, $"Everything about {article.Title}.")];
    }

    public ArticlePicture? Picture(ArticleTitle article)
    {
        Ask($"{article.Language}: picture of {article.Title}");
        return new ArticlePicture($"data:{article.Title}", "Photo: Jane Doe, CC BY 4.0");
    }

    public SavedArticles AllSaved() => new(OnDisk.Count, 0);

    public void RemoveSaved() => OnDisk.Clear();

    private void Ask(string what)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Asked.Add(what);
    }
}
