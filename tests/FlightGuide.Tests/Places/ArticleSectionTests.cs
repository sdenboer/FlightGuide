using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Tests.Places;

/// <summary>A whole Wikipedia article in sections, to read on the toolbar panel.</summary>
public class ArticleSectionTests
{
    [Fact]
    public void Every_section_comes_with_its_title_and_level()
    {
        var sections = ArticleSection.AllIn("A city [ˈsɪti].\n\n\n== History ==\n\n\n=== Romans ===\nA fort.\nIt burnt down.\n\n\n== 中国 ==\nTrains.");

        Assert.Equal(
            [new("", 1, "A city."), new("History", 2, ""), new("Romans", 3, "A fort.\nIt burnt down."), new("中国", 2, "Trains.")],
            sections);
    }

    [Fact]
    public void A_section_without_text_is_left_out_with_the_empty_ones_under_it()
    {
        var sections = ArticleSection.AllIn("A city.\n\n== Gallery ==\n\n\n== References ==\n\n=== Books ===\n\n== Sports ==\nFootball.\n\n== External links ==\n");

        Assert.Equal(["", "Sports"], sections.Select(section => section.Title));
    }

    [Theory]
    [InlineData("A village.", "A village.")]
    [InlineData("a == b == c\nx = 1", "a == b == c\nx = 1")]
    [InlineData("=======\nText.", "=======\nText.")]
    public void Without_titles_there_is_only_the_introduction(string article, string introduction)
    {
        Assert.Equal([new ArticleSection("", 1, introduction)], ArticleSection.AllIn(article));
    }

    [Fact]
    public void An_empty_article_has_no_sections()
    {
        Assert.Empty(ArticleSection.AllIn(""));
    }

    [Fact]
    public void The_short_text_is_the_introduction_and_the_history_with_its_own_sections()
    {
        var text = ArticleText.OfWholeArticle("A city.\n\n== Origins and history ==\nOld.\n\n=== Romans ===\nA fort.\n\n== Sports ==\nFootball.", "en");

        Assert.Equal([new("", 1, "A city."), new("History", 2, "Old."), new("Romans", 3, "A fort.")], text.Sections());
        Assert.Equal(["A village."], ArticleText.OfIntroduction("A village.").Sections().Select(section => section.Text));
    }
}
