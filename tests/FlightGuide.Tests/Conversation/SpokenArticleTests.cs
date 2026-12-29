using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Tests.Conversation;

/// <summary>What the voice gets of a section of a Wikipedia article.</summary>
public class SpokenArticleTests
{
    private static IReadOnlyList<string> Sentences(string text) => [.. SpokenArticle.SentencesOf("", text)];

    [Fact]
    public void The_title_and_each_line_are_sentences_of_their_own()
    {
        var sentences = SpokenArticle.SentencesOf("History", "A city. It is old!\nA list\n\n * \nof things\n\"Old.\" Very old.");

        Assert.Equal(["History", "A city.", "It is old!", "A list", "of things", "\"Old.\"", "Very old."], sentences);
    }

    [Theory]
    [InlineData("Built by J. R. R. Tolkien and Dr. Who, e.g. here.")]
    [InlineData("The No. 3 is in Washington, D.C. today.")]
    public void A_short_form_does_not_end_a_sentence(string sentence)
    {
        Assert.Equal([sentence], Sentences(sentence));
    }

    [Theory]
    [InlineData("St. Martin's stands near Mt. Everest.", "Saint Martin's stands near Mount Everest.")]
    [InlineData("Built c. 1300 or ca. 1310.", "Built around 1300 or around 1310.")]
    [InlineData("It is 99.21 km2 (38.31 sq mi).", "It is 99.21 square kilometres (38.31 square miles).")]
    [InlineData("At 8,516 m (27,940 ft), 4 per km2, 90 km/s and 5 mice.", "At 8,516 metres (27,940 feet), 4 per square kilometres, 90 km/s and 5 mice.")]
    [InlineData("The tower (  EYE-fəl; French: Tour Eiffel ) is high.", "The tower is high.")]
    [InlineData("At war 1674–1675.", "At war 1674 to 1675.")]
    [InlineData("Utrecht ( YOO-trekt; Dutch: ; Utrecht dialect: Ut(e)reg ) is a city (1122).", "Utrecht is a city (1122).")]
    [InlineData("The castle (Dutch: Kasteel de Haar) is big.", "The castle (Dutch: Kasteel de Haar) is big.")]
    public void Written_signs_become_words(string written, string spoken)
    {
        Assert.Equal([spoken], Sentences(written));
    }

    [Fact]
    public void The_beginning_is_three_sentences_without_what_is_between_brackets()
    {
        const string Text = "The Dom Tower (Dutch: Domtoren 'Cathedral Tower') of St. Martin is 112.5 metres (368.5 feet) high.\n"
            + "It was built from 1321 (or 1320 (not sure)) to 1382. (See also the church.) It stands alone. It has bells.";

        Assert.Equal(
            ["The Dom Tower of Saint Martin is 112.5 metres high.", "It was built from 1321 to 1382.", "It stands alone."],
            SpokenArticle.BeginningOf(Text, sentences: 3));
    }

    [Fact]
    public void A_long_sentence_at_the_beginning_counts_once()
    {
        var longSentence = string.Join(", ", Enumerable.Range(1, 60).Select(number => $"name {number}")) + ".";

        var pieces = SpokenArticle.BeginningOf($"{longSentence} Second. Third. Fourth.", sentences: 3);

        Assert.Equal(["Second.", "Third."], pieces.TakeLast(2));
        Assert.Equal(longSentence, string.Join(' ', pieces.SkipLast(2)));
    }

    [Fact]
    public void Without_a_text_there_is_no_beginning() => Assert.Empty(SpokenArticle.BeginningOf("", sentences: 3));

    [Fact]
    public void A_very_long_sentence_is_cut_without_losing_a_word()
    {
        var withCommas = string.Join(", ", Enumerable.Range(1, 200).Select(number => $"name {number}"));
        var withoutCommas = string.Join(' ', Enumerable.Range(1, 200).Select(number => $"word{number}"));
        var withNumbers = string.Concat(Enumerable.Repeat("1,234,567 and ", 50)).Trim();
        var withoutSpaces = new string('x', 1000);

        foreach (var sentence in new[] { withCommas, withoutCommas, withNumbers, withoutSpaces })
        {
            var pieces = Sentences(sentence);

            Assert.DoesNotContain(pieces, piece => piece.EndsWith("1,") || piece.EndsWith("234,"));
            Assert.All(pieces, piece => Assert.InRange(piece.Length, 1, SpokenArticle.LongestSentence));
            Assert.Equal(sentence.Replace(" ", ""), string.Concat(pieces).Replace(" ", ""));
        }
    }
}
