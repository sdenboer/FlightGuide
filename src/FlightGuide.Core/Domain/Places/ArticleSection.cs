using System.Text.RegularExpressions;

namespace FlightGuide.Core.Domain.Places;

/// <summary>A part of a Wikipedia article under its title. The introduction has no title; a subsection has a higher level than the section it is in.</summary>
public sealed partial record ArticleSection(string Title, int Level, string Text)
{
    private const int IntroductionLevel = 1;

    /// <summary>
    /// The sections of an article in plain text, with their titles as "== Title ==". One without text is left out (a table, a gallery or
    /// the references are not in the plain text), unless a subsection under it has text.
    /// </summary>
    public static IReadOnlyList<ArticleSection> AllIn(string article)
    {
        var titles = TitleLine().Matches(article);
        var sections = new List<ArticleSection> { new("", IntroductionLevel, TextBetween(article, 0, titles.FirstOrDefault())) };
        for (var i = 0; i < titles.Count; i++)
        {
            var title = titles[i];
            var text = TextBetween(article, title.Index + title.Length, titles.ElementAtOrDefault(i + 1));
            sections.Add(new ArticleSection(title.Groups["title"].Value, title.Groups["signs"].Length, text));
        }

        return WithoutEmpty(sections);
    }

    private static string TextBetween(string article, int start, Match? nextTitle) =>
        ArticleText.Readable(article[start..(nextTitle?.Index ?? article.Length)]);

    private static List<ArticleSection> WithoutEmpty(List<ArticleSection> sections)
    {
        var kept = new List<ArticleSection>();
        foreach (var section in Enumerable.Reverse(sections))                // from the end: whether a subsection stays is then already known
        {
            var hasSubsection = kept.Count > 0 && kept[^1].Level > section.Level && section.Title.Length > 0;
            if (section.Text.Length > 0 || hasSubsection)
            {
                kept.Add(section);
            }
        }

        kept.Reverse();
        return kept;
    }

    [GeneratedRegex(@"^(?<signs>={2,6}) *(?<title>[^=\n].*?) *\k<signs>[^\S\n]*$", RegexOptions.Multiline)]
    private static partial Regex TitleLine();
}
