using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>The places a question names: "tell me about the Dom Tower" is about the Dom Tower of Utrecht.</summary>
internal static partial class NamedPlaces
{
    /// <summary>The longest name first, and of equally long ones the first in the list. A name that is only spelled close counts when there is no other.</summary>
    public static IEnumerable<ListedPlace> In(string question, IEnumerable<ListedPlace> places)
    {
        var asked = Words(question);
        var candidates = places.ToList();
        var named = LongestFirst(candidates, name => Forms(name).Where(form => IsSaid(asked, form)));
        if (named.Count > 0)
        {
            return named;
        }

        var askedAsNames = Words(SentenceStart().Replace(question, start => start.Value.ToLowerInvariant()));
        return LongestFirst(candidates, name => Forms(name).Where(form => IsSaidAlmost(askedAsNames, form)));
    }

    private static List<ListedPlace> LongestFirst(List<ListedPlace> places, Func<string, IEnumerable<string[]>> formsSaid) =>
    [
        .. places
            .Select(place => (Place: place, Length: formsSaid(place.Name).Select(form => string.Concat(form).Length).DefaultIfEmpty().Max()))
            .Where(entry => entry.Length > 0)
            .OrderByDescending(entry => entry.Length)
            .Select(entry => entry.Place),
    ];

    /// <summary>
    /// How people say a name: "Laren, North Holland" is Laren, "Dom Tower of Utrecht" is the Dom Tower, and "Kasteel de Haar" is
    /// "the castle de Haar" or just "Haar". One word before "of" says too little: "Battle of Zutphen".
    /// </summary>
    private static IEnumerable<string[]> Forms(string name)
    {
        var plain = name.Split(" (")[0].Split(", ")[0];
        yield return Words(plain);
        if (Words(plain.Split(" of ")[0]) is { Length: > 1 } beforeOf)
        {
            yield return beforeOf;
        }

        if (AfterKind().Match(plain) is { Success: true } own)
        {
            yield return Words(own.Groups["own"].Value);
        }
    }

    private static bool IsSaid(string[] asked, string[] name) => Windows(asked, name.Length).Any(said =>
        IsNamed(said) && said.SequenceEqual(name, StringComparer.OrdinalIgnoreCase));

    /// <summary>A single word needs its capital: Best, Goes and Well are towns too.</summary>
    private static bool IsNamed(string[] said) => said.Length > 1 || HasCapital(said[0]);

    /// <summary>Speech recognition often gets a local name a little wrong. Only for words written as names: "bread" is not Breda.</summary>
    private static bool IsSaidAlmost(string[] asked, string[] name) => Windows(asked, name.Length).Any(said =>
        said.All(HasCapital) && CloseSpelling.Mistakes(string.Concat(said).ToLowerInvariant(), string.Concat(name).ToLowerInvariant()) is not null);

    private static bool HasCapital(string word) => char.IsUpper(word[0]);

    private static IEnumerable<string[]> Windows(string[] words, int length) => length == 0
        ? []
        : Enumerable.Range(0, Math.Max(0, words.Length - length + 1)).Select(start => words[start..(start + length)]);

    /// <summary>The words without accents and signs.</summary>
    private static string[] Words(string text)
    {
        var letters = text.Normalize(NormalizationForm.FormD).Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark);
        return [.. Word().Matches(string.Concat(letters)).Select(match => match.Value)];
    }

    /// <summary>The first word of a sentence has a capital without being a name: "Tell" is not Tiel.</summary>
    [GeneratedRegex(@"(?:^|[.!?])\W*\p{Lu}")]
    private static partial Regex SentenceStart();

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();

    /// <summary>"Château de Chambord", "Kasteel de Haar": the name after the kind of place.</summary>
    [GeneratedRegex(@"^\p{L}+ (?:de la|de|du|des|van|von) (?<own>\p{Lu}.*)$")]
    private static partial Regex AfterKind();
}
