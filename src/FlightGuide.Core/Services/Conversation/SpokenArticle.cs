using System.Text.RegularExpressions;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>A section of a Wikipedia article as sentences for the voice, with written signs in words.</summary>
public static partial class SpokenArticle
{
    /// <summary>
    /// In characters. The voice takes at most 510 sounds at once and silently leaves out the rest; "7,900,000" is far more sounds than characters.
    /// </summary>
    public const int LongestSentence = 200;

    private static readonly string[] EndsOfAPart = [", ", "; "];

    /// <summary>The voice spells these out: "K M two".</summary>
    private static readonly Dictionary<string, string> Units = new()
    {
        ["km2"] = "square kilometres",
        ["m2"] = "square metres",
        ["sq mi"] = "square miles",
        ["sq ft"] = "square feet",
        ["km"] = "kilometres",
        ["m"] = "metres",
        ["cm"] = "centimetres",
        ["mi"] = "miles",
        ["ft"] = "feet",
        ["ha"] = "hectares",
        ["kg"] = "kilograms",
    };

    /// <summary>The title is a sentence of its own.</summary>
    public static IEnumerable<string> SentencesOf(string title, string text)
    {
        var lines = text.Split('\n').Prepend(title);
        return lines.SelectMany(line => SentenceEnd().Split(InWords(line)))
            .SelectMany(InShortPieces)
            .Where(piece => piece.Any(char.IsLetterOrDigit));
    }

    /// <summary>
    /// The first sentences of a text, without what is between brackets: "(Dutch: Domtoren)" and "(368.5 feet)" are tiring to listen to.
    /// A very long sentence is more than one piece for the voice.
    /// </summary>
    public static IReadOnlyList<string> BeginningOf(string text, int sentences) =>
    [
        .. text.Split('\n')
            .SelectMany(line => SentenceEnd().Split(InWords(BetweenBrackets().Replace(line, ""))))
            .Where(sentence => sentence.Any(char.IsLetterOrDigit))
            .Take(sentences)
            .SelectMany(InShortPieces),
    ];

    private static string InWords(string line)
    {
        line = PronunciationLeftOver().Replace(line, "");
        line = Saint().Replace(line, "Saint ");
        line = Mount().Replace(line, "Mount ");
        line = Circa().Replace(line, "around ");
        line = Unit().Replace(line, unit => " " + Units[unit.Groups["unit"].Value]);
        return Range().Replace(line, " to ").Trim();
    }

    /// <summary>Cut at the last comma or semicolon that fits, or else between two words.</summary>
    private static IEnumerable<string> InShortPieces(string sentence)
    {
        while (sentence.Length > LongestSentence)
        {
            var fits = sentence[..LongestSentence];
            var end = EndsOfAPart.Max(sign => fits.LastIndexOf(sign, StringComparison.Ordinal)) + 1;
            end = end > 0 ? end : fits.LastIndexOf(' ');
            end = end > 0 ? end : LongestSentence;
            yield return sentence[..end].Trim();
            sentence = sentence[end..].Trim();
        }

        yield return sentence;
    }

    /// <summary>Not after an initial ("J. R. R. Tolkien") or a short form in the middle of a sentence.</summary>
    [GeneratedRegex(@"(?<=[.!?][""”’)]?)(?<!\b(?:\p{Lu}|Dr|Mr|Mrs|Ms|Jr|Sr|No|vs|e\.g|i\.e|approx|app|lit)\.)\s+")]
    private static partial Regex SentenceEnd();

    /// <summary>What is left between brackets when the phonetic signs are gone: "( YOO-trekt; Dutch: ; Utrecht dialect: Ut(e)reg )".</summary>
    [GeneratedRegex(@" ?\((?=\s|(?:[^()]|\([^()]*\))*:\s*[;,)])(?:[^()]|\([^()]*\))*\)")]
    private static partial Regex PronunciationLeftOver();

    /// <summary>Also with brackets inside it: "(built in 1382 (or 1383))".</summary>
    [GeneratedRegex(@" ?\((?:[^()]|\([^()]*\))*\)")]
    private static partial Regex BetweenBrackets();

    [GeneratedRegex(@"\bSt\. (?=\p{Lu})")]
    private static partial Regex Saint();

    [GeneratedRegex(@"\bMt\. (?=\p{Lu})")]
    private static partial Regex Mount();

    [GeneratedRegex(@"\bca?\. ?(?=\d)")]
    private static partial Regex Circa();

    /// <summary>Behind a number, or as in "inhabitants per km2".</summary>
    [GeneratedRegex(@"(?<=\d|\bper)\s(?<unit>km2|m2|sq mi|sq ft|km|m|cm|mi|ft|ha|kg)(?![\w/])")]
    private static partial Regex Unit();

    /// <summary>"1674–1675".</summary>
    [GeneratedRegex(@"(?<=\d)\s*–\s*(?=\d)")]
    private static partial Regex Range();
}
