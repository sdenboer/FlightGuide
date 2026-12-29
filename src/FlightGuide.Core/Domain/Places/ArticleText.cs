using System.Text.RegularExpressions;

namespace FlightGuide.Core.Domain.Places;

/// <summary>
/// What the guide may tell about a place: the introduction of its Wikipedia article and the start of the history section.
/// History is null when only the introduction has been fetched, and empty when the article has no history section.
/// </summary>
/// <param name="Rest">The start of the other sections, for when the guide speaks up about the place. Null when it has not been fetched.</param>
public sealed partial record ArticleText(string Introduction, string? History, string? Rest = null)
{
    /// <summary>For the guide, introduction and history together: more makes every question slower and dearer.</summary>
    public const int MostCharacters = 3000;

    /// <summary>With a history to tell, the introduction leaves room for it.</summary>
    public const int MostOfIntroductionWithHistory = 1500;

    /// <summary>For the one place the guide speaks up about: a short introduction alone often has nothing worth telling.</summary>
    public const int MostCharactersOfASight = 4000;

    private const string SentenceEnd = ". ";
    private const string LeftOut = "(...)";
    private const string HistoryTitle = "History";

    /// <summary>The word for history in a section title, for each language FlightGuide has Wikipedia articles in.</summary>
    private static readonly IReadOnlyDictionary<string, string> HistoryWords = new Dictionary<string, string>
    {
        ["en"] = "history",
        ["de"] = "geschichte",
        ["nl"] = "geschiedenis",
        ["fr"] = "histoire",
        ["es"] = "historia",
        ["it"] = "storia",
        ["pl"] = "historia",
        ["pt"] = "história",
        ["ru"] = "история",
        ["ja"] = "歴史",
        ["zh"] = "历史",
    };

    public bool IsWhole => History is not null && Rest is not null;

    public static ArticleText OfIntroduction(string introduction) => new(Cut(Readable(introduction), MostCharacters), History: null);

    /// <summary>From a whole article in plain text, with its sections under "== Title ==".</summary>
    public static ArticleText OfWholeArticle(string article, string language)
    {
        var parts = SectionTitle().Split(article);                  // the introduction, then each title followed by its section
        var introduction = Readable(parts[0]);
        var history = HistoryIn(parts, language);
        var text = history.Length == 0
            ? new ArticleText(Cut(introduction, MostCharacters), "")
            : WithHistory(Cut(introduction, MostOfIntroductionWithHistory), history);
        return text with { Rest = Cut(OtherSections(parts, language), MostCharactersOfASight - text.ForTheGuide().Length) };
    }

    /// <summary>The text for the guide; empty when the article says nothing.</summary>
    public string ForTheGuide() => string.IsNullOrEmpty(History) ? Introduction : $"{Introduction}\nHistory: {History}";

    /// <summary>The text for when the guide speaks up about this place: more of it than for a question.</summary>
    public string ForASight() => string.IsNullOrEmpty(Rest) ? ForTheGuide() : $"{ForTheGuide()}\n{Rest}";

    /// <summary>To read on the toolbar panel.</summary>
    public IReadOnlyList<ArticleSection> Sections() =>
        ArticleSection.AllIn(string.IsNullOrEmpty(History) ? Introduction : $"{Introduction}\n== {HistoryTitle} ==\n{History}");

    private static ArticleText WithHistory(string introduction, string history) => new(introduction, Cut(history, MostCharacters - introduction.Length));

    private static string HistoryIn(string[] parts, string language)
    {
        for (var i = 1; i < parts.Length - 1; i += 2)
        {
            if (IsHistory(parts[i], language))
            {
                return Readable(parts[i + 1]);
            }
        }

        return "";
    }

    private static bool IsHistory(string title, string language) =>
        HistoryWords.TryGetValue(language, out var word) && title.Contains(word, StringComparison.OrdinalIgnoreCase);

    private static string OtherSections(string[] parts, string language)
    {
        var sections = new List<string>();
        for (var i = 1; i < parts.Length - 1; i += 2)
        {
            var text = Readable(parts[i + 1]);
            if (text.Length > 0 && !IsHistory(parts[i], language))
            {
                sections.Add($"{parts[i]}: {text}");
            }
        }

        return string.Join("\n", sections);
    }

    /// <summary>Without "[ˈytrɛxt]": the guide would copy the signs into its answer, and the voice cannot say them.</summary>
    internal static string Readable(string text) => Pronunciation().Replace(text, "").Trim();

    /// <summary>Cut off after a whole sentence, so the guide never reads half a fact.</summary>
    internal static string Cut(string text, int most)
    {
        if (text.Length <= most)
        {
            return text;
        }

        var end = text.LastIndexOf(SentenceEnd, most, StringComparison.Ordinal);
        return end > 0 ? text[..(end + 1)] : text[..most];
    }

    /// <summary>A long text without its middle, in whole sentences: how something ended is at the end.</summary>
    internal static string BeginningAndEnd(string text, int most)
    {
        if (text.Length <= most)
        {
            return text;
        }

        var half = most / 2;
        var end = text[^half..];
        var firstWholeSentence = end.IndexOf(SentenceEnd, StringComparison.Ordinal);
        return $"{Cut(text, half)}\n{LeftOut}\n{(firstWholeSentence < 0 ? end : end[(firstWholeSentence + SentenceEnd.Length)..])}";
    }

    [GeneratedRegex(@" ?\[[^\]]*\]")]
    private static partial Regex Pronunciation();

    [GeneratedRegex(@"^== (?!=)(.+?) ==\s*$", RegexOptions.Multiline)]
    private static partial Regex SectionTitle();
}
