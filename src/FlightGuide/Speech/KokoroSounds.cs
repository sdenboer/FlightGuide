using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using KokoroSharp.Processing;

namespace FlightGuide.Speech;

/// <summary>
/// Fits the IPA the guide writes for local names ("[Akureyri](/ˈaːkʏrˌeiːrɪ/)") to the sounds Kokoro can say, using PanPhon
/// (https://github.com/dmort27/panphon, MIT): every IPA segment as a vector of phonetic features. A sound Kokoro cannot
/// say becomes the sayable one with the fewest different features, so the Icelandic ʏ becomes a close rounded vowel
/// instead of being dropped.
/// </summary>
internal sealed partial class KokoroSounds
{
    private const string PanPhonTable = "FlightGuide.Speech.panphon-ipa-all.csv";
    private const string Language = "en-us";
    private const string StressMarks = "ˈˌ";
    private const string SyllableBreak = ".";
    private const int Syllabic = 0;                                    // PanPhon's first feature: the sound carries a syllable, like a vowel

    private readonly Dictionary<string, sbyte[]> features;
    private readonly int longest;
    private readonly HashSet<string> sayable;
    private readonly List<string> sayableInTableOrder;
    private readonly IReadOnlySet<char> vocabulary;
    private readonly ConcurrentDictionary<string, string> nearest = new();

    /// <param name="panPhonRows">The lines of PanPhon's ipa_all.csv, header first.</param>
    /// <param name="vocabulary">The characters Kokoro has a token for.</param>
    /// <param name="keptAsIs">Does Misaki leave this IPA unchanged inside a [name](/ipa/) literal?</param>
    public KokoroSounds(IEnumerable<string> panPhonRows, IReadOnlySet<char> vocabulary, Func<string, bool> keptAsIs)
    {
        features = panPhonRows.Skip(1)
            .Select(line => line.Split(','))
            .Where(cells => cells.Length > 1)
            .Select(cells => (Ipa: cells[0].Normalize(NormalizationForm.FormC), Features: cells[1..].Select(Feature).ToArray()))
            .GroupBy(row => row.Ipa)
            .ToDictionary(group => group.Key, group => group.First().Features);
        longest = features.Keys.Max(ipa => ipa.Length);
        this.vocabulary = vocabulary;
        sayableInTableOrder = [.. features.Keys.Where(ipa => ipa.All(vocabulary.Contains) && keptAsIs(ipa))];
        sayable = [.. sayableInTableOrder];
    }

    /// <summary>With PanPhon's table from the exe, and Kokoro's own vocabulary and Misaki.</summary>
    public static KokoroSounds Load() => new(
        PanPhonRows(),
        Tokenizer.Vocab.Keys.ToHashSet(),
        ipa => Tokenizer.Phonemize($"[x](/{ipa}/)", Language).Trim() == ipa);

    private static IEnumerable<string> PanPhonRows()
    {
        using var stream = typeof(KokoroSounds).Assembly.GetManifestResourceStream(PanPhonTable)!;
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } row)
        {
            yield return row;
        }
    }

    /// <summary>The sentence, with the IPA of every marked-up name fitted to Kokoro's sounds.</summary>
    public string Fit(string sentence) =>
        Marked().Replace(sentence, match => $"[{match.Groups["name"].Value}](/{FitIpa(match.Groups["ipa"].Value)}/)");

    /// <summary>
    /// The IPA cut into PanPhon segments, longest match first. Sayable segments stay; the others become the nearest
    /// sayable one. What is not a segment (length, spaces) stays when Kokoro knows it.
    /// A stress mark moves to right before the vowel, where Kokoro expects it. Dictionaries put it before the whole
    /// syllable ("ˈsteːl"), and then Kokoro breaks the word in odd places.
    /// The dots between syllables go: Kokoro reads them as full stops, and pauses inside the name.
    /// </summary>
    public string FitIpa(string ipa)
    {
        ipa = ipa.Normalize(NormalizationForm.FormC).Replace(SyllableBreak, "");
        var fitted = new StringBuilder();
        var stress = "";
        for (var at = 0; at < ipa.Length;)
        {
            if (StressMarks.Contains(ipa[at]))
            {
                stress = ipa[at].ToString();
                at++;
                continue;
            }

            var length = Enumerable.Range(1, Math.Min(longest, ipa.Length - at)).Reverse()
                .FirstOrDefault(size => features.ContainsKey(ipa.Substring(at, size)));
            if (length == 0)
            {
                if (vocabulary.Contains(ipa[at]))
                {
                    fitted.Append(ipa[at]);
                }

                at++;
                continue;
            }

            var segment = ipa.Substring(at, length);
            var sound = sayable.Contains(segment) ? segment : nearest.GetOrAdd(segment, Nearest);
            if (CarriesSyllable(segment) || CarriesSyllable(sound))
            {
                fitted.Append(stress);
                stress = "";
            }

            fitted.Append(sound);
            at += length;
        }

        return fitted.ToString();
    }

    private bool CarriesSyllable(string segment) => features[segment][Syllabic] > 0;

    /// <summary>The sayable segment that differs in the fewest features (Hamming distance).</summary>
    private string Nearest(string segment)
    {
        var wanted = features[segment];
        return sayableInTableOrder.MinBy(candidate => features[candidate].Zip(wanted).Count(pair => pair.First != pair.Second))!;
    }

    private static sbyte Feature(string cell) => cell switch
    {
        "+" => 1,
        "-" => -1,
        _ => 0,
    };

    [GeneratedRegex(@"\[(?<name>[^\[\]]+)\]\(/(?<ipa>[^/()]*)/\)")]
    private static partial Regex Marked();
}
