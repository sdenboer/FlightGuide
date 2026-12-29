using System.Text.RegularExpressions;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>
/// Cuts text into sentences while it streams in: after a full stop, "!" or "?" and a space. The last piece may not be finished yet.
/// "St." and "Mt." end a sentence too: the guide is told not to abbreviate.
/// </summary>
public static partial class SentenceSplitter
{
    public static string[] Split(string text) => SentenceEnd().Split(text);

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex SentenceEnd();
}
