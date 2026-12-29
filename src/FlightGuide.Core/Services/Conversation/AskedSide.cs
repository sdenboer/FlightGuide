using System.Text.RegularExpressions;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>The side of the plane a question names ("on my left", "behind us", "at my two o'clock").</summary>
/// <param name="Words">The side in words, for the guide.</param>
/// <param name="Has">Is this place on that side? Never one that is right below.</param>
internal sealed partial record AskedSide(string Words, Func<ListedPlace, bool> Has)
{
    private const int HoursOnTheClock = 12;
    private const string StraightAhead = "straight ahead";

    /// <summary>"In front of the castle" and "on the right of the river" are no side of the plane.</summary>
    private const string OfThePlane = @"(?!\s+of\s+(?!(?:us|me|the\s+plane)\b))";

    private const string EndOfPhrase = @"\s*(?:$|[^\w\s-])";

    /// <summary>What may follow "on the left": so not "the left bank" or "the right road".</summary>
    private const string EndOfSide =
        @"(?=" + EndOfPhrase + @"|\s+(?:of|there|here|now|then|down|over|below|ahead|behind|near|next|in|with|and|or|is|are|was|that|this|please|again|called|we)\b)";

    private static readonly string[] Hours = ["one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve"];

    /// <summary>Null when the question names no side, or sides that do not go together ("left or right").</summary>
    public static AskedSide? In(string question)
    {
        if (ClockPosition().Match(question) is { Success: true } position)
        {
            return AroundHour(HourOf(position.Groups["hour"].Value));
        }

        var named = NamedSides(question).Distinct().ToList();
        var asked = named.Select(PartsOf).Aggregate((IEnumerable<string>?)null, (both, parts) => both?.Intersect(parts) ?? parts)?.ToList() ?? [];
        return asked.Count == 0 ? null : new AskedSide(string.Join(", ", named), place => place.Side is { } side && asked.Contains(side));
    }

    private static AskedSide AroundHour(int hour)
    {
        int[] hours = [hour == 1 ? HoursOnTheClock : hour - 1, hour, hour == HoursOnTheClock ? 1 : hour + 1];
        return new AskedSide($"around {hour} o'clock", place => place.Side != Sides.RightBelow && place.Clock is { } clock && hours.Contains(clock));
    }

    private static int HourOf(string hour) =>
        int.TryParse(hour, out var number) ? number : Array.FindIndex(Hours, word => word.Equals(hour, StringComparison.OrdinalIgnoreCase)) + 1;

    private static IEnumerable<string> NamedSides(string question)
    {
        foreach (Match match in LeftOrRight().Matches(question))
        {
            yield return match.Groups["side"].Value.ToLowerInvariant();
        }

        if (AheadOfUs().Match(question) is { Success: true } ahead)
        {
            yield return ahead.Groups["straight"].Success ? StraightAhead : Sides.Ahead;
        }

        if (BehindUs().IsMatch(question))
        {
            yield return Sides.Behind;
        }
    }

    /// <summary>"On my left" is also what is ahead on the left or behind on the left.</summary>
    private static string[] PartsOf(string side) => side switch
    {
        Sides.Left => [Sides.AheadLeft, Sides.Left, Sides.BehindLeft],
        Sides.Right => [Sides.AheadRight, Sides.Right, Sides.BehindRight],
        Sides.Behind => [Sides.BehindLeft, Sides.Behind, Sides.BehindRight],
        StraightAhead => [Sides.Ahead],
        _ => [Sides.AheadLeft, Sides.Ahead, Sides.AheadRight],
    };

    [GeneratedRegex(@"\b(?<hour>1[0-2]|[1-9]|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve) o'?clock\b", RegexOptions.IgnoreCase)]
    private static partial Regex ClockPosition();

    /// <summary>Only as a place ("on my left", "out the right window", "left side"): not "we left Utrecht", "what's left" or "right now".</summary>
    [GeneratedRegex(
        @"\b(?:(?:on|to|at|out|off|from|over)\s+(?:of\s+)?(?:my|our|the|your|that|this)\s+(?:far\s+)?(?<side>left|right)|(?<side>left|right)(?=[\s-](?:hand[\s-])?(?:side|window)\b))"
        + @"(?:[\s-]hand)?(?:\s+(?:side|window|wing))?" + OfThePlane + EndOfSide,
        RegexOptions.IgnoreCase)]
    private static partial Regex LeftOrRight();

    /// <summary>Not "go ahead".</summary>
    [GeneratedRegex(
        @"(?<!\bgo\s+(?:right\s+)?)\b(?:(?<straight>(?:straight|dead)\s+ahead|(?:off|on)\s+the\s+nose)|ahead|in\s+front)\b" + OfThePlane, RegexOptions.IgnoreCase)]
    private static partial Regex AheadOfUs();

    /// <summary>Not "the story behind that castle".</summary>
    [GeneratedRegex(@"\bbehind(?:\s+(?:us|me|the\s+plane)\b|(?=" + EndOfPhrase + "))", RegexOptions.IgnoreCase)]
    private static partial Regex BehindUs();
}
