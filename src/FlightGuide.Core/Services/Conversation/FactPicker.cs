using System.Text.RegularExpressions;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>Which places a question is most likely about, so the guide gets the Wikipedia texts of the right ones.</summary>
internal static class FactPicker
{
    /// <summary>Closer than this comes first, however famous the places further away are.</summary>
    private const double NearNm = 10;

    /// <summary>For a question about one side: enough to choose from.</summary>
    private const int MostOnOneSide = 5;

    private static readonly string[] MostFamousFirst = ["famous", "national", "local"];

    /// <summary>The places in the guide book that have a Wikipedia article: near and best known first, and what fits the tour counts as one step more famous.</summary>
    public static IReadOnlyList<ListedPlace> BestFirst(GuideBook guideBook) =>
    [
        .. InOrder(new[] { guideBook.PlacesBelow, guideBook.YourPicks, guideBook.Around, guideBook.AheadNow, guideBook.AheadCourse, guideBook.Passed, guideBook.NearbyTowns, guideBook.Recommendations }
            .SelectMany(list => list ?? [])
            .Where(place => place.Wikipedia == true)
            .Concat(guideBook.Cities ?? [])                              // always from an article
            .DistinctBy(place => place.Name)),
    ];

    /// <summary>The best known places on the side the pilot asks about, with or without an article, closest first.</summary>
    public static IReadOnlyList<ListedPlace> OnSide(GuideBook guideBook, AskedSide side) =>
        [.. InOrder(guideBook.EveryPlace().Where(side.Has).DistinctBy(place => place.Name)).Take(MostOnOneSide).OrderBy(place => place.DistNm)];

    /// <summary>
    /// The places the question names, then the place the last answer was about (named most often), then the places on the side the pilot asks about, closest first, and
    /// then the rest.
    /// </summary>
    /// <param name="bestFirst">The places in the guide book, from <see cref="BestFirst"/>.</param>
    /// <param name="knownPlaces">Every place with an article this flight: the last answer may be about one that is not in the guide book any more.</param>
    public static IEnumerable<ListedPlace> ForQuestion(
        string question, string lastAnswer, IReadOnlyList<ListedPlace> bestFirst, IEnumerable<ListedPlace> knownPlaces)
    {
        var known = knownPlaces.ToList();
        var named = NamedPlaces.In(question, bestFirst.Concat(known).DistinctBy(place => place.Name));
        var side = AskedSide.In(question);
        var onThatSide = bestFirst.Where(place => side?.Has(place) == true).OrderBy(place => place.DistNm);
        return named.Concat(JustTold(lastAnswer, known)).Concat(onThatSide).Concat(bestFirst).DistinctBy(place => place.Name);
    }

    private static IEnumerable<ListedPlace> InOrder(IEnumerable<ListedPlace> places) => places
        .OrderBy(place => place.DistNm > NearNm)
        .ThenBy(FameStep)
        .ThenBy(place => place.DistNm);

    private static int FameStep(ListedPlace place)
    {
        var step = place.Fame is { } fame ? Array.IndexOf(MostFamousFirst, fame) : MostFamousFirst.Length;
        return place.FitsTour == true ? step - 1 : step;
    }

    private static IEnumerable<ListedPlace> JustTold(string lastAnswer, IEnumerable<ListedPlace> knownPlaces) => knownPlaces
        .Select(place => (Place: place, Named: Mentions(lastAnswer, place.Name)))
        .Where(entry => entry.Named.Count > 0)
        .OrderByDescending(entry => entry.Named.Count)
        .ThenBy(entry => entry.Named[0].Index)
        .ThenByDescending(entry => entry.Place.Name.Length)          // "Utrecht Cathedral" before "Utrecht"
        .Select(entry => entry.Place)
        .Take(1);

    private static MatchCollection Mentions(string text, string name) =>
        Regex.Matches(text, $@"(?<!\w){Regex.Escape(name)}(?!\w)", RegexOptions.IgnoreCase);
}
