using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Filters;
using FlightGuide.Core.Services.Guide;
using FlightGuide.Data;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.GoldenFlights;

/// <summary>
/// Recorded flights: what the app said every second, and what the guide's tools answered. The app must still say the same,
/// second by second. After a change that is meant to change the guide book, record them again: set FLIGHTGUIDE_RECORD_GOLDEN=1 and run these tests (dotnet test --filter Category=Golden),
/// then look at the difference in the golden files before you keep it.
/// </summary>
[Trait("Category", "Golden")]
public abstract class GoldenFlightTests(string goldenFile, string fixtureFolder = "")
{
    private static readonly LookupKind[] AllLookups = [LookupKind.Map, LookupKind.Wikipedia, LookupKind.Borders];

    private static bool Recording => Environment.GetEnvironmentVariable("FLIGHTGUIDE_RECORD_GOLDEN") == "1";

    [Fact]
    public void Every_second_has_the_same_guide_book_as_recorded()
    {
        var (guide, clock, tools) = GuideOverTheFixtures(fixtureFolder);
        var differences = new List<string>();
        var recorded = new List<string>();

        foreach (var step in TestFiles.GoldenSteps(goldenFile))
        {
            clock.Seconds = step.GetProperty("t").GetDouble();
            guide.Update(ReadSample(step.GetProperty("sample")));
            foreach (var kind in AllLookups.Where(guide.IsLookupDue))
            {
                guide.RunLookup(kind);
            }

            var guideBook = guide.CurrentGuideBook();
            if (Recording)
            {
                recorded.Add(Record(step, guideBook, tools));
                continue;
            }

            var second = $"t+{clock.Seconds - 1_700_000_000:0}";
            differences.AddRange(JsonCompare.Differences(ToNode(step.GetProperty("snapshot")), PageJson.Of(guideBook), second));
            if (step.TryGetProperty("tools", out var expectedTools))
            {
                differences.AddRange(CompareTools(tools, guideBook, expectedTools, second));
            }
        }

        if (Recording)
        {
            File.WriteAllLines(TestFiles.Golden(goldenFile), recorded);
        }

        Assert.True(differences.Count == 0, Summary(differences));
    }

    /// <summary>One step as this app answers it: the same time, sample and tool calls, with this app's guide book and answers.</summary>
    private static string Record(JsonElement step, GuideBook guideBook, ToolRunner tools)
    {
        var line = new JsonObject
        {
            ["t"] = step.GetProperty("t").GetDouble(),
            ["sample"] = ToNode(step.GetProperty("sample")),
            ["snapshot"] = PageJson.Of(guideBook),
        };
        if (step.TryGetProperty("tools", out var calls))
        {
            var answers = new JsonObject();
            foreach (var call in calls.EnumerateObject())
            {
                answers[call.Name] = tools.Run(call.Name, guideBook);
            }

            line["tools"] = answers;
        }

        return line.ToJsonString();
    }

    private static (TourGuide Guide, FakeClock Clock, ToolRunner Tools) GuideOverTheFixtures(string folder)
    {
        var catalog = FilterCatalogFile.Load();
        var store = new SqlitePlaceStore(TestFiles.Fixture(folder, "map.sqlite"), TestFiles.Fixture(folder, "wiki.sqlite"), catalog);
        var regions = new JsonRegionStore(TestFiles.Fixture(folder, "regions.json"));
        var filters = new SelectedFilters(catalog, new JsonActiveFiltersStore(TestFiles.Fixture(folder, "filters.json")));
        var clock = new FakeClock();
        // Speaking up looks farther around for its stories; these flights are about the guide book.
        var settings = new FakeSettings { Current = new GuideSettings { SpeaksUp = false, HiddenPlaces = [.. TestFiles.HiddenPlaces(folder).Select(name => new HiddenPlace(name))] } };
        var guide = new TourGuide(clock, settings, filters, store, regions, FameFile.Load(), LanguagesFile.Load(), new FakeHeardStories());
        return (guide, clock, new ToolRunner(new LookAndFind(store, settings)));
    }

    private static List<string> CompareTools(ToolRunner tools, GuideBook guideBook, JsonElement expectedTools, string second)
    {
        var differences = new List<string>();
        foreach (var expected in expectedTools.EnumerateObject())
        {
            var actual = tools.Run(expected.Name, guideBook);
            differences.AddRange(JsonCompare.Differences(ToNode(expected.Value), actual, $"{second} {expected.Name}"));
        }

        return differences;
    }

    private static FlightReading ReadSample(JsonElement json) => new(
        Latitude: json.GetProperty("lat").GetDouble(),
        Longitude: json.GetProperty("lon").GetDouble(),
        AltitudeFeet: json.GetProperty("alt_ft").GetDouble(),
        HeightAboveGroundFeet: json.GetProperty("agl_ft").GetDouble(),
        HeadingDegrees: json.GetProperty("heading").GetDouble(),
        TrackDegrees: json.GetProperty("track").GetDouble(),
        SpeedKnots: json.GetProperty("speed_kt").GetDouble(),
        OnGround: json.GetProperty("on_ground").GetBoolean());

    private static JsonNode? ToNode(JsonElement element) => JsonNode.Parse(element.GetRawText());

    /// <summary>The same kind of difference grouped (a number differing in every second of the flight is one line).</summary>
    private static string Summary(List<string> differences)
    {
        var groups = differences
            .GroupBy(difference => System.Text.RegularExpressions.Regex.Replace(difference.Split(':')[0], @"t\+\d+|\[\d+\]", "#"))
            .OrderByDescending(group => group.Count())
            .Take(15)
            .Select(group => $"{group.Count()}x {group.Key}  e.g. {group.First()}");
        return $"{differences.Count} differences:\n" + string.Join("\n", groups);
    }

    /// <summary>Runs a recorded tool call ("look 12 1.0", "find Dom") the way Claude Desktop would.</summary>
    private sealed class ToolRunner(LookAndFind tools)
    {
        public JsonNode? Run(string call, GuideBook guideBook)
        {
            var words = call.Split(' ', 3);
            if (words[0] == "find")
            {
                return PageJson.Of(tools.Find(guideBook, call["find ".Length..]));
            }

            int? clock = words[1] == "None" ? null : int.Parse(words[1], CultureInfo.InvariantCulture);
            double? distance = words[2] == "None" ? null : double.Parse(words[2], CultureInfo.InvariantCulture);
            return PageJson.Of(tools.Look(guideBook, clock, distance));
        }
    }
}

/// <summary>A gentle loop around Utrecht at 95 kt, from the demo flight.</summary>
public sealed class DemoFlightGoldenTests() : GoldenFlightTests("demo.jsonl");

/// <summary>Take-off from Hilversum, a border crossing, circling, a teleport and a flight out to sea.</summary>
public sealed class TakeoffAndCircleGoldenTests() : GoldenFlightTests("takeoff-and-circle.jsonl");

/// <summary>From Innsbruck east over the Zillertal Alps and back: peaks for the skyline, and one place that is hidden.</summary>
public sealed class AlpsPassGoldenTests() : GoldenFlightTests("alps-pass.jsonl", "alps");
