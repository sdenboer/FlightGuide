using System.Text.RegularExpressions;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>
/// The guide is asked to write local names with their IPA ("[Utrecht](/ˈytrɛxt/)"), but does not always. Every name of a place nearby
/// that the guide wrote plain gets its IPA from the pronouncer, in the place's own language: a Wikipedia article's language, or for a
/// map name the area's language, the most common non-English Wikipedia language nearby. English names and names in other
/// scripts stay as they are, and so does what the guide marked itself.
/// </summary>
public sealed partial class LocalNamePronunciation
{

    private readonly Regex? names;
    private readonly Dictionary<string, string> languageOf;

    public LocalNamePronunciation(IEnumerable<LocalName> nearby)
    {
        var all = nearby.Where(name => name.Name.Length > 1).ToList();
        var area = all.Select(name => name.Language).OfType<string>().Where(language => language != LocalName.English)
            .GroupBy(language => language).OrderByDescending(group => group.Count()).Select(group => group.Key).FirstOrDefault();
        languageOf = all
            .Select(name => (name.Name, Language: name.Language ?? area))
            .Where(name => name.Language is not null && name.Language != LocalName.English && LatinOnly().IsMatch(name.Name) && !name.Name.Any(char.IsDigit))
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
        var parts = Marked().Split(sentence);                         // plain text and the guide's own markup, taking turns
        for (var i = 0; i < parts.Length; i += 2)
        {
            parts[i] = names.Replace(parts[i], match =>
            {
                var ipa = pronouncer.Ipa(match.Value, languageOf[match.Value]);
                if (string.IsNullOrWhiteSpace(ipa))
                {
                    return match.Value;
                }

                var language = languageOf[match.Value];
                added.Add($"{match.Value} /{ipa}/ (espeak {language})");
                return $"[{match.Value}](/{ipa}/)";
            });
        }

        return (string.Concat(parts), added);
    }

    [GeneratedRegex(@"(\[[^\[\]]+\]\(/[^/()]*/\))")]
    private static partial Regex Marked();

    /// <summary>Letters in the Latin alphabet (with its accents), spaces, hyphens, apostrophes and dots only.</summary>
    [GeneratedRegex(@"^[\p{IsBasicLatin}\p{IsLatin-1Supplement}\p{IsLatinExtended-A}\p{IsLatinExtended-B}\p{IsLatinExtendedAdditional}’]+$")]
    private static partial Regex LatinOnly();
}
