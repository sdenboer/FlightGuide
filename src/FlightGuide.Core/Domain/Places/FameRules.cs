
namespace FlightGuide.Core.Domain.Places;

/// <summary>Every number and Wikidata list of the fame score, as they are in fame.json: none of them is in the code.</summary>
public sealed record FameRules(
    FameMinimums MinimumScore,
    bool OneStepLowerForTour,
    double LeastViews,
    IReadOnlyDictionary<string, double> CountsAs,
    double EventOnItsTour,
    TownRules Town,
    BoostRules Boost,
    RecommendationRules Recommendations,
    YardstickRules Yardstick,
    ClimbRules Climb,
    HeritageTownRules HeritageTown,
    string WorldHeritage,
    IReadOnlyDictionary<string, string> KindWithoutWikidata,
    IReadOnlyList<KindList> Kinds,
    IReadOnlyList<KindList> TourKinds,
    IReadOnlyList<string> TourKindsAtNormalMinimum,
    IReadOnlySet<string> NeverOnATour,
    IReadOnlySet<string> EventKinds,
    PastRules Past);

/// <summary>The least score for each step of the Fame button.</summary>
public sealed record FameMinimums(double Famous, double National, double Local, double Everything);

/// <param name="WorldCityScore">An ordinary town with this score is a world city (Paris): it stays in the Recommendations.</param>
public sealed record TownRules(
    double NormalViewsPerResident, double LeastFactor, double MostFactor, double OrdinaryBelowViewsPerResident, double WorldCityScore);

/// <summary>Quiet regions count more, by the views of the place at <paramref name="Rank"/> around.</summary>
/// <param name="WikipediaTypes">The articles that count for it: Wikipedia's own types of things to see.</param>
public sealed record BoostRules(
    double WithinNm, int Rank, double TypicalViews, double Most, double Power, double LeastViews, double RoundDegrees, IReadOnlySet<string> WikipediaTypes);

/// <summary>Close places of the same group count less, so the Recommendations spread out; the last spots are for Atlas Obscura, this far from the others.</summary>
public sealed record RecommendationRules(double CloseNm, double CloseCountsAs, double MostTownsShare, int AtlasObscuraSpots, double AtlasObscuraApartNm);

/// <summary>All views are scaled so that the article at this rank has this many.</summary>
public sealed record YardstickRules(int Rank, double Views);

/// <summary>How many steps up Wikidata's tree of kinds to look.</summary>
public sealed record ClimbRules(int StepsToAKind, int StepsToATour);

/// <summary>A town this small whose World Heritage sight has its name is that sight.</summary>
public sealed record HeritageTownRules(long FewerPeopleThan, double WithinNm);

/// <summary>Which articles make a story about the past, by their Wikidata kinds.</summary>
/// <param name="LeastCharacters">A shorter article has too little to tell.</param>
/// <param name="LatestYear">Something later is too close to people who are still alive.</param>
/// <param name="Never">Crime and crashes.</param>
/// <param name="NotOneSpot">A war or a campaign: its point on the map is not where it happened.</param>
/// <param name="Events">Fighting is one too: see <paramref name="Fighting"/>.</param>
/// <param name="Families">An article about a family tells what happened to them.</param>
/// <param name="Places">Places that only have a past.</param>
/// <param name="DigSites">Those as well, unless people still live there.</param>
public sealed record PastRules(
    long LeastCharacters,
    double LeastViews,
    int LatestYear,
    IReadOnlySet<string> Never,
    IReadOnlySet<string> NotOneSpot,
    IReadOnlySet<string> Events,
    IReadOnlySet<string> Fighting,
    IReadOnlySet<string> Families,
    IReadOnlySet<string> Persons,
    IReadOnlySet<string> Places,
    IReadOnlySet<string> DigSites);

/// <summary>A kind of place ("sight") or a tour's tag ("history"), with the Wikidata kinds that make it one.</summary>
public sealed record KindList(string Name, IReadOnlySet<string> Wikidata);

/// <summary>The names of the kinds of places that the code treats in a way of their own.</summary>
public static class PlaceKind
{
    public const string Town = "town";
    public const string Sight = "sight";
    public const string Area = "area";
    public const string Hospital = "hospital";
    public const string Prison = "prison";

    /// <summary>Nothing to fly to: a company, an event, a person.</summary>
    public const string No = "no";

    /// <summary>The tag of the places on Atlas Obscura; the other tags come from Wikidata.</summary>
    public const string CuriositiesTag = "curiosities";
}
