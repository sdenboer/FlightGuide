using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Tests.Places;

/// <summary>What the guide gets to read of a Wikipedia article.</summary>
public class ArticleTextTests
{
    [Fact]
    public void The_introduction_and_the_history_are_kept_and_the_rest_is_left_out()
    {
        var text = ArticleText.OfWholeArticle(
            "Utrecht is a city.\n\n\n== Climate ==\nIt rains.\n\n\n== History ==\n=== Romans ===\nThe Romans built a fort.\n\n\n== Sports ==\nFootball.", "en");

        Assert.Equal("Utrecht is a city.\nHistory: === Romans ===\nThe Romans built a fort.", text.ForTheGuide());
        Assert.True(text.IsWhole);
    }

    [Theory]
    [InlineData("nl", "Geschiedenis")]
    [InlineData("de", "Name und Geschichte")]
    public void The_history_section_is_found_in_other_languages(string language, string sectionTitle)
    {
        Assert.Equal("Intro.\nHistory: Old.", ArticleText.OfWholeArticle($"Intro.\n\n== {sectionTitle} ==\nOld.", language).ForTheGuide());
    }

    [Fact]
    public void Without_a_history_section_there_is_only_the_introduction()
    {
        var text = ArticleText.OfWholeArticle("A small village.\n\n== Sports ==\nFootball.", "en");

        Assert.Equal("A small village.", text.ForTheGuide());
        Assert.True(text.IsWhole);                                   // so it is not asked for again
    }

    [Fact]
    public void Speaking_up_also_gets_the_start_of_the_other_sections()
    {
        const string sentence = "The towers are red. ";
        var text = ArticleText.OfWholeArticle($"A castle.\n\n== Gallery ==\n\n== History ==\nOld.\n\n== Looks ==\n{string.Concat(Enumerable.Repeat(sentence, 500))}", "en");

        Assert.Equal("A castle.\nHistory: Old.", text.ForTheGuide());
        Assert.StartsWith("A castle.\nHistory: Old.\nLooks: The towers are red.", text.ForASight());
        Assert.InRange(text.ForASight().Length, ArticleText.MostCharactersOfASight - sentence.Length, ArticleText.MostCharactersOfASight + 1);
    }

    [Fact]
    public void Pronunciations_are_left_out()
    {
        var text = ArticleText.OfWholeArticle("Vaassen [ˈvaːsə(n)] is a village.\n\n== History ==\nNear Epe [ˈeːpə].", "en");

        Assert.Equal("Vaassen is a village.\nHistory: Near Epe.", text.ForTheGuide());
    }

    [Fact]
    public void A_long_text_is_cut_after_a_whole_sentence()
    {
        var sentence = "This is a sentence of exactly fifty characters ok. ";
        var article = string.Concat(Enumerable.Repeat(sentence, 100));

        var introduction = ArticleText.OfIntroduction(article);
        var whole = ArticleText.OfWholeArticle($"{article}\n== History ==\n{article}", "en");

        Assert.InRange(introduction.Introduction.Length, ArticleText.MostCharacters - sentence.Length, ArticleText.MostCharacters);
        Assert.EndsWith("ok.", introduction.Introduction);
        Assert.InRange(whole.Introduction.Length, 1, ArticleText.MostOfIntroductionWithHistory);
        Assert.InRange(whole.Introduction.Length + whole.History!.Length, 1, ArticleText.MostCharacters);
        Assert.EndsWith("ok.", whole.History);
    }
}
