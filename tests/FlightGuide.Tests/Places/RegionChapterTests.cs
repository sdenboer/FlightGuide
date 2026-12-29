using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Tests.Places;

/// <summary>The sections of a Wikipedia article, sorted into topics for the stories about a region.</summary>
public class RegionChapterTests
{
    private const int EnoughForAStory = 600;

    private static readonly ArticleTitle Utah = new("en", "Utah");

    private static ArticleSection Section(string title, int level = 2, int length = EnoughForAStory) => new(title, level, new string('x', length));

    private static IEnumerable<string> Topics(params ArticleSection[] sections) => RegionChapter.AllIn(Utah, sections).Select(chapter => chapter.Topic);

    [Theory]
    [InlineData("History", "past")]
    [InlineData("Flora and fauna", "nature")]
    [InlineData("Indigenous peoples", "people")]
    [InlineData("Geology and geological history", "land")]
    public void A_word_in_the_title_tells_the_topic(string title, string topic) => Assert.Equal([topic], Topics(Section(title)));

    [Fact]
    public void A_subsection_is_about_the_same_as_the_section_it_is_in_unless_its_title_says_otherwise() =>
        Assert.Equal(["past", "nature"], Topics(Section("History", length: 0), Section("Bronze Age", level: 3), Section("Wildlife", level: 3)));

    [Fact]
    public void Dull_sections_are_left_out_with_everything_under_them() =>
        Assert.Empty(Topics(Section("Demographics"), Section("Indigenous peoples", level: 3), Section("Sports history")));

    [Fact]
    public void Short_sections_about_the_same_topic_are_one_chapter() =>
        Assert.Equal(["nature"], Topics(Section("Flora", length: 300), Section("Fauna", length: 300)));

    [Fact]
    public void Only_an_article_without_any_chapter_gets_its_introduction()
    {
        var introduction = new ArticleSection("", 1, "Utah is a state.");

        Assert.Equal(["introduction"], Topics(introduction, Section("History", length: 100)));
        Assert.Equal(["past"], Topics(introduction, Section("History")));
    }

    [Fact]
    public void The_beginning_is_the_first_text_without_its_title()
    {
        var text = new string('x', EnoughForAStory);
        var chapter = RegionChapter.AllIn(Utah, [Section("History", length: 0), new ArticleSection("Bronze Age", 3, text), Section("Iron Age", level: 3)]).Single();

        Assert.StartsWith("Bronze Age: x", chapter.Text);
        Assert.Equal(text, chapter.Beginning);
    }

    [Fact]
    public void The_beginning_of_a_long_story_is_its_introduction()
    {
        var story = RegionChapter.StoryOf(Utah, PastArticle.Event, [new ArticleSection("", 1, "It burned."), Section("Aftermath", length: 4000)]).Single();

        Assert.Equal("It burned.", story.Beginning);
    }

    [Fact]
    public void A_long_topic_is_cut_off() =>
        Assert.InRange(RegionChapter.AllIn(Utah, [Section("History", length: 9000)]).Single().Text.Length, 1, ArticleText.MostCharacters);
}
