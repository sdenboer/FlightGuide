using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Tests.Fakes;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>"What's next?", "what did we see?" and "plan a tour": FlightGuide works out the answer, the guide only says it.</summary>
public class OnRequestTests
{
    private readonly TestGuide test = new();
    private readonly ApiTools tools;

    public OnRequestTests()
    {
        test.Settings.Filters = TempData.Catalog.Resolve(SavedFilterChoices.Nothing with { Fame = "national" });
        var secrets = new FakeSecretStore();
        tools = new ApiTools(new FakeLookAndFind(), new NoSearch(), secrets, test.Guide, new SettingsEditor(test.Settings, secrets, FakeModelCatalog.NoChoices));
    }

    private static Place Article(string name, double score, double distanceNm, double bearing) =>
        WikipediaPlace(name, name, "Wikipedia landmark", Point(distanceNm, bearing), score, broad: true);

    private static Story StoryAbout(string name) => new([new ListedPlace { Name = name }], IsFiller: false);

    private void Fly() => test.Fly(Sample(Start, track: 0));

    /// <summary>The tool's answer, as Claude gets it.</summary>
    private JsonNode Ask(string tool)
    {
        var guideBook = test.Guide.CurrentGuideBook();                          // it comes with every message
        return JsonNode.Parse(tools.Run(tool, [], guideBook))!;
    }

    private static string[] Names(JsonNode answer) => [.. answer.AsArray().Select(place => (string)place!["name"]!)];

    [Fact]
    public void Next_is_the_highest_score_ahead_that_was_not_told()
    {
        test.Places.Add(
            Article("Behind", 900_000, 10, 180), Article("Off The Side", 800_000, 10, 46), Article("Too Far", 700_000, 41, 0),
            Article("Ordinary Town", 390_000, 10, 0) with { Kind = PlaceKind.Town, OrdinaryTown = true },
            Article("Told Castle", 350_000, 10, 0), Article("Best Castle", 300_000, 20, 44), Article("Nearer Castle", 200_000, 5, 0),
            Article("Not Famous Enough", 20_000, 5, 0));
        Fly();
        test.Guide.MarkTold(StoryAbout("Told Castle"));

        var answer = Ask("whats_next");

        Assert.Equal(["Best Castle"], Names(answer));
        Assert.Equal((20.0, 1, "044°T", 10.0), ((double)answer[0]!["dist_nm"]!, (int)answer[0]!["clock"]!, (string)answer[0]!["hdg_to_fly"]!, (double)answer[0]!["eta_min"]!));
        Assert.Equal(answer.ToJsonString(), Ask("whats_next").ToJsonString());
    }

    [Fact]
    public void A_world_city_can_be_next()
    {
        test.Places.Add(Article("Paris", 900_000, 20, 0) with { Kind = PlaceKind.Town, OrdinaryTown = true });
        Fly();

        Assert.Equal(["Paris"], Names(Ask("whats_next")));
    }

    [Fact]
    public void With_nothing_there_the_tools_say_so()
    {
        Fly();

        Assert.StartsWith("Nothing special ahead", (string)Ask("whats_next")!);
        Assert.StartsWith("Nothing yet", (string)Ask("flight_recap")!);
        Assert.StartsWith("Nothing to plan", (string)Ask("plan_tour")!);
        Assert.StartsWith("There is no plan", (string)Ask("accept_plan")!);
    }

    [Fact]
    public void The_recap_is_what_was_told_in_order()
    {
        Fly();
        test.Guide.MarkTold(StoryAbout("Zoo"));
        test.Clock.Advance(600);
        test.Guide.MarkTold(StoryAbout("Abbey"));
        test.Clock.Advance(60);
        test.Guide.Update(Sample(Start, track: 0));

        var recap = Ask("flight_recap");

        Assert.Equal(["Zoo", "Abbey"], Names(recap));
        Assert.Equal([11, 1], recap.AsArray().Select(place => (int)place!["min_ago"]!));
    }

    [Fact]
    public void A_plan_is_the_five_highest_scores_each_time_the_nearest_next()
    {
        test.Places.Add(
            Article("Far North", 90_000, 30, 0), Article("North", 80_000, 10, 315), Article("East", 70_000, 12, 90), Article("South", 60_000, 15, 180),
            Article("West", 50_000, 20, 270), Article("Sixth", 40_000, 5, 45));
        Fly();

        var plan = Ask("plan_tour");

        // From the start North (10); from there West (15) is nearer than East (20) and Far North (24), and so on.
        Assert.Equal(["North", "West", "South", "East", "Far North"], Names(plan));
        Assert.Equal([10, 15, 25, 19, 32], plan.AsArray().Select(stop => (int)(double)stop!["leg_nm"]!));
        Assert.Equal(plan.ToJsonString(), Ask("plan_tour").ToJsonString());
    }

    [Fact]
    public void A_told_place_is_never_in_a_plan()
    {
        test.Places.Add(Article("North", 80_000, 10, 315), Article("East", 70_000, 12, 90));
        Fly();
        test.Guide.MarkTold(StoryAbout("North"));

        Assert.Equal(["East"], Names(Ask("plan_tour")));
    }

    [Fact]
    public void Yes_to_the_plan_adds_the_stops_to_your_picks()
    {
        var before = new PickedPlace("x", "Old Pick", "historic castle", "castles", 37.18, -113, Wikipedia: true);
        test.Settings.Current = test.Settings.Current with { PickedPlaces = [before] };
        test.Places.Add(Article("North", 80_000, 10, 315), Article("East", 70_000, 12, 90));
        Fly();
        Ask("plan_tour");
        Assert.Equal([before], test.Settings.Current.PickedPlaces);

        Assert.Contains("North, East", (string)Ask("accept_plan")!);

        Assert.Equal(["Old Pick", "North", "East"], test.Settings.Current.PickedPlaces.Select(pick => pick.Name));
        Assert.Equal(["North", "Old Pick", "East"], test.Guide.CurrentGuideBook().YourPicks!.Select(pick => pick.Name));
        Assert.StartsWith("There is no plan", (string)Ask("accept_plan")!);
    }
}
