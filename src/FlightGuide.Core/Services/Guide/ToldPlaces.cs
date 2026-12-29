using System.Text.RegularExpressions;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Guide;

/// <summary>
/// The places the guide has already told you about this flight, in order. The guide never speaks up about them again (you can always ask).
/// A place is known by its Wikidata number; when one of the two has no number, by its simple name.
/// </summary>
internal sealed class ToldPlaces
{
    private readonly List<(ListedPlace Place, double Seconds)> told = [];
    private readonly HashSet<string> numbers = [];
    private readonly HashSet<string> names = [];
    private readonly HashSet<string> namesWithoutNumber = [];

    public IReadOnlyList<(ListedPlace Place, double Seconds)> InOrder => told;

    public bool Contains(string name, string? wikidata)
    {
        var simple = PlaceNames.Simplify(name);
        return wikidata is null ? names.Contains(simple) : numbers.Contains(wikidata) || namesWithoutNumber.Contains(simple);
    }

    public void Add(ListedPlace place, double nowSeconds)
    {
        if (Contains(place.Name, place.Wikidata))
        {
            return;
        }

        var simple = PlaceNames.Simplify(place.Name);
        names.Add(simple);
        if (place.Wikidata is { } number)
        {
            numbers.Add(number);
        }
        else
        {
            namesWithoutNumber.Add(simple);
        }

        told.Add((place, nowSeconds));
    }

    public void Forget()
    {
        told.Clear();
        numbers.Clear();
        names.Clear();
        namesWithoutNumber.Clear();
    }

    /// <summary>
    /// The places whose name is in the text, in the order of the text. Whole words only, and the longest name wins ("Utrecht Centraal"
    /// is not Utrecht). A name of one word must have its capitals: Best and Echt are towns, and also just words.
    /// </summary>
    public static IEnumerable<ListedPlace> NamedIn(string text, IEnumerable<ListedPlace> places)
    {
        var byName = places
            .Select(place => (Name: place.Name.Split(" (")[0], Place: place))
            .Where(entry => entry.Name.Length > 1)
            .GroupBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Place, StringComparer.OrdinalIgnoreCase);
        if (byName.Count == 0)
        {
            return [];
        }

        var choices = byName.Keys.OrderByDescending(name => name.Length).ThenBy(name => name, StringComparer.Ordinal)
            .Select(name => name.Contains(' ') ? $"(?i:{Regex.Escape(name)})" : Regex.Escape(name));
        return Regex.Matches(text, $@"(?<![\p{{L}}\p{{N}}])(?:{string.Join('|', choices)})(?![\p{{L}}\p{{N}}])")
            .Select(match => byName[match.Value]).Distinct();
    }
}
