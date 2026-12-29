using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Ports.Out;

/// <summary>The texts and pictures of Wikipedia articles: from the internet once, and after that from the disk.</summary>
public interface IArticleTexts
{
    /// <summary>At most this many titles in one <see cref="FetchIntroductions"/>.</summary>
    int MostTitlesAtOnce { get; }

    /// <summary>The text that was fetched before, or null.</summary>
    ArticleText? Saved(ArticleTitle article);

    /// <summary>Fetches and saves the introductions of articles in one language. One that did not come along this time is left out.</summary>
    /// <exception cref="ArticlesNotAvailableException">Wikipedia cannot be reached, or asks to wait.</exception>
    IReadOnlyDictionary<ArticleTitle, ArticleText> FetchIntroductions(string language, IReadOnlyList<string> titles);

    /// <summary>Fetches and saves the introduction and the history of one article.</summary>
    /// <exception cref="ArticlesNotAvailableException">Wikipedia cannot be reached, or asks to wait.</exception>
    ArticleText FetchWithHistory(ArticleTitle article);

    /// <summary>Fetches the whole article, every section of it. Not saved: only the pilot who asks for it reads this much.</summary>
    /// <exception cref="ArticlesNotAvailableException">Wikipedia cannot be reached, or asks to wait.</exception>
    IReadOnlyList<ArticleSection> FetchEverySection(ArticleTitle article);

    /// <summary>The main picture, saved or fetched. Null when the article has no picture that may be shown.</summary>
    /// <exception cref="ArticlesNotAvailableException">Wikipedia cannot be reached, or asks to wait.</exception>
    ArticlePicture? Picture(ArticleTitle article);

    SavedArticles AllSaved();

    /// <summary>Removes every saved text and picture; each is fetched again when it is needed. Throws when a file cannot be deleted.</summary>
    void RemoveSaved();
}
