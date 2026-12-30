using System.Text.RegularExpressions;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>
/// The guide is asked to write local names with their IPA ("[Utrecht](/ˈytrɛxt/)"), but does not always. Every name of a place nearby
/// that the guide wrote plain gets, word by word, IPA from the pronouncer for the words the voice does not know in English, in the
/// language of the country or province below. Words it knows, names without a language and names in other scripts stay as they are.
/// </summary>
public sealed partial class LocalNamePronunciation
{

    private readonly Regex? names;
    private readonly Dictionary<string, string> languageOf;

    public LocalNamePronunciation(IEnumerable<LocalName> nearby)
    {
        var all = nearby.Where(name => name.Name.Length > 1).ToList();
        languageOf = all
            .Select(name => (name.Name, name.Language))
            .Where(name => name.Language is not null && LatinOnly().IsMatch(name.Name) && !name.Name.Any(char.IsDigit))
            .GroupBy(name => name.Name)
            .ToDictionary(group => group.Key, group => group.First().Language!);
        names = languageOf.Count == 0
            ? null
            : new Regex(@"(?<![\p{L}\p{N}])(?:" + string.Join('|', languageOf.Keys.OrderByDescending(name => name.Length).Select(Regex.Escape)) + @")(?![\p{L}\p{N}])");
    }

    /// <summary>The sentence with every plain local name marked up; also the names added, for the log: "Lek /lˈɛk/ (espeak nl)".</summary>
    public (string Sentence, IReadOnlyList<string> Added) AddMissing(string sentence, IPronouncer pronouncer)
    {
        if (names is null)
        {
            return (sentence, []);
        }

        var added = new List<string>();
        var parts = Markup().Split(sentence);                         // plain text and the guide's own markup, taking turns
        for (var i = 0; i < parts.Length; i += 2)
        {
            parts[i] = names.Replace(parts[i], name => Words().Replace(name.Value, word => Marked(word.Value, languageOf[name.Value], pronouncer, added)));
        }

        return (string.Concat(parts), added);
    }

    /// <summary>A name the guide marked itself is said in English after all when the voice knows every word of it.</summary>
    public static string WithoutEnglishMarkup(string sentence, IPronouncer pronouncer) => MarkedName().Replace(sentence, match =>
    {
        var name = match.Groups["name"].Value;
        return Words().Matches(name).All(word => pronouncer.IsEnglishWord(word.Value)) ? name : match.Value;
    });

    private static string Marked(string word, string language, IPronouncer pronouncer, List<string> added)
    {
        var ipa = pronouncer.IsEnglishWord(word) ? null : pronouncer.Ipa(word, language);
        if (string.IsNullOrWhiteSpace(ipa))
        {
            return word;
        }

        added.Add($"{word} /{ipa}/ (espeak {language})");
        return $"[{word}](/{ipa}/)";
    }

    [GeneratedRegex(@"(\[[^\[\]]+\]\(/[^/()]*/\))")]
    private static partial Regex Markup();

    [GeneratedRegex(@"\[(?<name>[^\[\]]+)\]\(/[^/()]*/\)")]
    private static partial Regex MarkedName();

    /// <summary>A word of a name; hyphens and apostrophes stay inside it.</summary>
    [GeneratedRegex(@"[\p{L}\p{M}]+(?:['\u2019\-][\p{L}\p{M}]+)*")]
    private static partial Regex Words();

    /// <summary>Letters in the Latin alphabet (with its accents), spaces, hyphens, apostrophes and dots only.</summary>
    [GeneratedRegex(@"^[\p{IsBasicLatin}\p{IsLatin-1Supplement}\p{IsLatinExtended-A}\p{IsLatinExtended-B}\p{IsLatinExtendedAdditional}’]+$")]
    private static partial Regex LatinOnly();
}
