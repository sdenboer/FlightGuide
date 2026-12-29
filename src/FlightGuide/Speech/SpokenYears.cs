using System.Globalization;
using System.Text.RegularExpressions;

namespace FlightGuide.Speech;

/// <summary>
/// Kokoro leaves a gap between the two numbers of a year, in digits or in words: "fourteen, eighty-two". With a hyphen,
/// "fourteen-eighty-two", it says them as one. Two such numbers next to each other are a year (or a time, "ten twenty", which is said
/// as one too). Years like 1702 and 1900 have no gap, so Kokoro gets their digits.
/// </summary>
internal static partial class SpokenYears
{
    private const int FirstCentury = 10;
    private const int FirstDecade = 2;

    private static readonly string[] Centuries =
        ["ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty"];

    private static readonly string[] Decades = ["twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    private static readonly string[] Units = ["", "-one", "-two", "-three", "-four", "-five", "-six", "-seven", "-eight", "-nine"];

    public static string Join(string sentence) => YearInWords().Replace(YearInDigits().Replace(sentence, InWords), "${century}-${decade}");

    private static string InWords(Match year) =>
        $"{Centuries[Number(year, "century") - FirstCentury]}-{Decades[Number(year, "decade") - FirstDecade]}{Units[Number(year, "unit")]}";

    private static int Number(Match year, string part) => int.Parse(year.Groups[part].Value, CultureInfo.InvariantCulture);

    /// <summary>Four digits on their own: not "1674-1675", "1970s" or a part of a longer number.</summary>
    [GeneratedRegex(@"(?<![\w.,-])(?<century>1[0-9]|20)(?<decade>[2-9])(?<unit>[0-9])(?![\w-]|[.,][0-9])")]
    private static partial Regex YearInDigits();

    [GeneratedRegex(
        @"\b(?<century>ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty)"
        + @" (?<decade>twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex YearInWords();
}
