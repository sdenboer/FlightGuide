using System.Text.RegularExpressions;

namespace FlightGuide.Core.Domain.Settings;

/// <summary>Did the pilot only ask for more of the same, in one of the follow-up phrases? Then there is no need to guess what the question is about.</summary>
internal static partial class MoreRequest
{
    /// <summary>Only when a phrase is all that was said: "tell me more jokes" is a new question. Capitals and punctuation do not matter.</summary>
    public static bool Is(string said, IEnumerable<string> phrases) => Usable(phrases).Any(phrase => Simple(phrase) == Simple(said));

    /// <summary>The phrases without those that have no words, and each only once.</summary>
    public static IReadOnlyList<string> Usable(IEnumerable<string> phrases) =>
        [.. phrases.Select(phrase => phrase.Trim()).Where(phrase => Simple(phrase).Length > 0).DistinctBy(Simple)];

    /// <summary>Only the words, in small letters with one space between them.</summary>
    private static string Simple(string text) => NoWord().Replace(text, " ").Trim().ToLowerInvariant();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex NoWord();
}
