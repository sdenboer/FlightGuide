using System.Text.RegularExpressions;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>
/// The guide writes local place names with their pronunciation, in Misaki's syntax: "[Utrecht](/ˈytrɛxt/)".
/// The voice needs the markup; the page and the log show only the name.
/// </summary>
public static partial class NameMarkup
{
    /// <summary>The text with every "[name](/ipa/)" written as just "name".</summary>
    public static string Plain(string text) => Marked().Replace(text, "${name}");

    /// <summary>Each marked name with its IPA: "Lek /lɛk/".</summary>
    public static IEnumerable<string> Pairs(string text) =>
        Marked().Matches(text).Select(match => $"{match.Groups["name"].Value} {Ipa(match.Value)}");

    /// <summary>
    /// The guide does not always keep to the syntax. "Blois [blwa]" becomes "Blois", and "[Fectio](/fˈɛktjoː)" without its last slash
    /// becomes "Fectio": the voice would read the signs out. "[1736](/ˈnaɪntiːn ˈθɜːti sˈɪks/)" becomes "1736": the voice would say the
    /// wrong year. Good markup and other text between brackets stay.
    /// </summary>
    public static string WithoutLooseIpa(string text)
    {
        var withoutNumbers = Number().Replace(text, "${number}");
        var withoutBroken = Broken().Replace(withoutNumbers, "${name}");
        return Loose().Replace(withoutBroken, "");
    }

    private static string Ipa(string marked) => marked[(marked.IndexOf("](", StringComparison.Ordinal) + 2)..^1];

    [GeneratedRegex(@"\[(?<name>[^\[\]]+)\]\(/[^/()]*/\)")]
    internal static partial Regex Marked();

    /// <summary>A year or another number with its own pronunciation.</summary>
    [GeneratedRegex(@"\[(?<number>[0-9][0-9.,]*)\]\(/[^/()]*/\)")]
    private static partial Regex Number();

    /// <summary>"[name](/ipa" that does not end as it should, or with brackets inside the IPA.</summary>
    [GeneratedRegex(@"\[(?<name>[^\[\]]+)\](?!\(/[^/()]*/\))\(/(?:[^/\[\]]*/\)|[^/\[\]()]*[)\]])")]
    private static partial Regex Broken();

    /// <summary>
    /// Between brackets without a capital: text with a sign that only IPA has, or one word straight after a name ("Blois [blwa]").
    /// </summary>
    [GeneratedRegex(@"\s?\[(?=[^\]]*[\p{IsIPAExtensions}\p{IsSpacingModifierLetters}\p{IsCombiningDiacriticalMarks}])[^\[\]\p{Lu}]+\](?!\()|(?<=\p{Lu}[\p{L}'’-]*|/\))\s?\[\p{Ll}+\](?!\()")]
    private static partial Regex Loose();
}
