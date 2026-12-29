using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Data;

/// <summary>
/// fame.json, part of the exe: every number and Wikidata list of the fame score. A number that is missing, or a Wikidata number
/// that is no Wikidata number, stops the app with a message that says which one: a score with a guessed number is worse than none.
/// </summary>
internal static partial class FameFile
{
    private const string ResourceName = "FlightGuide.Data.fame.json";
    private const string Comment = "_comment";
    private const string EventOnItsTour = "eventOnItsTour";

    private static readonly Lazy<FameRules> FromTheExe = new(() => Parse(Text()));

    public static FameRules Load() => FromTheExe.Value;

    public static string Text()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static FameRules Parse(string json)
    {
        var file = new Section(JsonNode.Parse(json)!.AsObject(), "");
        var minimum = file.Child("minimumScore");
        var countsAs = file.Child("countsAs");
        var town = file.Child("town");
        var boost = file.Child("boost");
        var recommendations = file.Child("recommendations");
        var yardstick = file.Child("yardstick");
        var climb = file.Child("climb");
        var heritage = file.Child("heritageTown");
        var kinds = file.Child("wikidataKinds");
        var tours = file.Child("tourKinds");
        var past = file.Child("past");
        var worth = countsAs.Names().Where(name => name != EventOnItsTour).ToDictionary(name => name, countsAs.Number);
        foreach (var name in kinds.Names().Where(name => !worth.ContainsKey(name)))
        {
            throw Problem($"\"countsAs\" has no number for \"{name}\"");
        }

        // The order of "countsAs" decides which kind a place with several kinds is.
        return new FameRules(
            new FameMinimums(minimum.Number("famous"), minimum.Number("national"), minimum.Number("local"), minimum.Number("everything")),
            file.Flag("oneStepLowerForTour"),
            file.Number("leastViews"),
            worth,
            countsAs.Number(EventOnItsTour),
            new TownRules(
                town.Number("normalViewsPerResident"), town.Number("leastFactor"), town.Number("mostFactor"),
                town.Number("ordinaryBelowViewsPerResident"), town.Number("worldCityScore")),
            new BoostRules(
                boost.Number("withinNm"), (int)boost.Number("rank"), boost.Number("typicalViews"), boost.Number("most"), boost.Number("power"),
                boost.Number("leastViews"), boost.Number("roundDegrees"), boost.Texts("wikipediaTypes").ToHashSet()),
            new RecommendationRules(
                recommendations.Number("closeNm"), recommendations.Number("closeCountsAs"), recommendations.Number("mostTownsShare"),
                (int)recommendations.Number("atlasObscuraSpots"), recommendations.Number("atlasObscuraApartNm")),
            new YardstickRules((int)yardstick.Number("rank"), yardstick.Number("views")),
            new ClimbRules((int)climb.Number("stepsToAKind"), (int)climb.Number("stepsToATour")),
            new HeritageTownRules((long)heritage.Number("fewerPeopleThan"), heritage.Number("withinNm")),
            WikidataNumber(file.Word("worldHeritage"), "worldHeritage"),
            file.Child("kindWithoutWikidata") is var without ? without.Names().ToDictionary(name => name, without.Word) : [],
            [.. worth.Keys.Select(name => new KindList(name, kinds.Child(name).WikidataNumbers()))],
            [.. tours.Names().Select(name => new KindList(name, tours.Child(name).WikidataNumbers()))],
            file.Texts("tourKindsAtNormalMinimum"),
            file.Child("neverOnATour").WikidataNumbers(),
            file.Child("eventKinds").WikidataNumbers(),
            new PastRules(
                (long)past.Number("leastCharacters"), past.Number("leastViews"), (int)past.Number("latestYear"),
                past.Child("never").WikidataNumbers(), past.Child("notOneSpot").WikidataNumbers(), past.Child("events").WikidataNumbers(),
                past.Child("fighting").WikidataNumbers(), past.Child("families").WikidataNumbers(), past.Child("persons").WikidataNumbers(),
                past.Child("places").WikidataNumbers(), past.Child("digSites").WikidataNumbers()));
    }

    private static string WikidataNumber(string text, string where) =>
        WikidataNumberForm().IsMatch(text) ? text : throw Problem($"\"{text}\" in \"{where}\" is not a Wikidata number (Q and digits)");

    private static InvalidOperationException Problem(string what) => new($"fame.json: {what}.");

    [GeneratedRegex("^Q[1-9][0-9]*$")]
    private static partial Regex WikidataNumberForm();

    private sealed class Section(JsonObject json, string path)
    {
        public IEnumerable<string> Names() => json.Select(entry => entry.Key).Where(name => name != Comment);

        public Section Child(string name) => new(Get(name) as JsonObject ?? throw Problem($"\"{path}{name}\" is not a list of names and values"), $"{path}{name}.");

        public double Number(string name) =>
            Get(name) is JsonValue value && value.GetValueKind() == JsonValueKind.Number ? value.GetValue<double>() : throw Problem($"\"{path}{name}\" is not a number");

        public bool Flag(string name) =>
            Get(name) is JsonValue value && value.TryGetValue(out bool flag) ? flag : throw Problem($"\"{path}{name}\" is not true or false");

        public string Word(string name) =>
            Get(name) is JsonValue value && value.TryGetValue(out string? text) ? text : throw Problem($"\"{path}{name}\" is not a text");

        public IReadOnlyList<string> Texts(string name) =>
            Get(name) is JsonArray list ? [.. list.Select(item => item!.GetValue<string>())] : throw Problem($"\"{path}{name}\" is not a list");

        /// <summary>The Wikidata numbers of this list; their names next to them are for the reader.</summary>
        public IReadOnlySet<string> WikidataNumbers() => Names().Select(name => WikidataNumber(name, path.TrimEnd('.'))).ToHashSet();

        private JsonNode Get(string name) => json[name] ?? throw Problem($"\"{path}{name}\" is missing");
    }
}
