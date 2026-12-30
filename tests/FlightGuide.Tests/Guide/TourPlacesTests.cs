using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>What fits your tour comes in one Fame step sooner, ticked or not, and first in the Recommendations.</summary>
public class TourPlacesTests
{
    private readonly TestGuide test = new();

    /// <summary>An article around you, of kind "sight" unless you say otherwise, that fits the tours with these tags.</summary>
    private static Place Fitting(string name, double score, double tourScore, string[] tags, string kind = PlaceKind.Sight, LatLon? at = null) =>
        new(name, name, "Wikipedia landmark", PlaceSource.Wikipedia, "w_landmark", [at ?? Point(1.0 + (name.Length / 20.0), 90)], HasWikipediaArticle: true,
            Kind: kind, Score: score, TourScore: tourScore, Tours: tags, HasBroadType: true);

    private void Fly(string? tour, string fame = "national", IReadOnlyDictionary<string, CustomTour>? mine = null)
    {
        test.Settings.Filters = TempData.Catalog.Resolve(new SavedFilterChoices(tour, fame, mine ?? SavedFilterChoices.Nothing.MyTours));
        test.Fly(Sample(Start, track: 0.0));
    }

    private List<string> Around(string? tour, string fame = "national", IReadOnlyDictionary<string, CustomTour>? mine = null)
    {
        Fly(tour, fame, mine);
        return [.. test.Names(test.Guide.CurrentGuideBook().Around)];
    }

    [Theory]
    [InlineData("famous", 31_000, true)]
    [InlineData("famous", 29_000, false)]
    [InlineData("national", 5_100, true)]
    [InlineData("national", 4_900, false)]
    [InlineData("local", 10, true)]
    public void A_place_that_fits_needs_one_step_less(string fame, double score, bool listed)
    {
        test.Places.Add(Fitting("Old Fort", score, score, ["history"]));

        Assert.Equal(listed, Around("history", fame).Contains("Old Fort"));
        Assert.DoesNotContain("Old Fort", fame == "local" ? [] : Around("nature", fame));
    }

    [Fact]
    public void A_famous_place_shows_on_every_tour()
    {
        test.Places.Add(Fitting("Big Museum", 200_000, 200_000, ["culture"]));

        Assert.All(TempData.Catalog.Tours, tour => Assert.Contains("Big Museum", Around(tour.Id, "famous")));
    }

    [Fact]
    public void A_place_that_fits_uses_its_tour_score()
    {
        // A station counts for 0.4 of its readers, except on the tour about engineering.
        test.Places.Add(Fitting("Grand Station", 25_000, 62_500, ["engineering"], kind: "station"));

        Assert.DoesNotContain("Grand Station", Around("sightseeing"));
        Assert.Contains("Grand Station", Around("engineering", "famous"));
    }

    [Fact]
    public void Architecture_fits_culture_but_keeps_the_normal_minimum()
    {
        test.Places.Add(
            Fitting("Nice House", 12_000, 12_000, ["architecture"]), Fitting("Grand House", 40_000, 40_000, ["architecture"]),
            Fitting("Little Theatre", 12_000, 12_000, ["culture", "architecture"]));

        Assert.Equal(["Grand House", "Little Theatre"], Around("culture").Order());
    }

    [Fact]
    public void Nothing_fits_a_tour_of_your_own_so_the_normal_minimum_applies()
    {
        test.Places.Add(Fitting("Old Fort", 12_000, 12_000, ["history"]), Fitting("Big Fort", 40_000, 40_000, ["history"]));
        var mine = new Dictionary<string, CustomTour> { ["History too"] = new("", TempData.Catalog.TicksOf("history", SavedFilterChoices.Nothing)!) };

        Assert.Equal(["Big Fort"], Around("my:History too", mine: mine));
    }

    [Fact]
    public void An_event_shows_on_history_and_not_on_sightseeing()
    {
        var battle = Fitting("Big Battle", 0, 60_000, ["history", "military"], kind: PlaceKind.No) with { Filter = "w_ev_war", Type = "Wikipedia event" };
        test.Places.Add(battle);

        Assert.Contains("Big Battle", Around("history"));
        Assert.Contains("Big Battle", Around("military"));
        Assert.DoesNotContain("Big Battle", Around("sightseeing", "everything"));
        Assert.DoesNotContain("Big Battle", Around("nature", "everything"));
    }

    [Fact]
    public void A_place_on_atlas_obscura_fits_the_tour_of_curiosities()
    {
        test.Places.Add(Fitting("Odd Thing", 6_000, 6_000, ["curiosities"]));

        Assert.Contains("Odd Thing", Around("curiosities"));
        Assert.DoesNotContain("Odd Thing", Around("sightseeing"));
    }

    [Fact]
    public void Half_the_recommendations_go_to_the_tour_first_with_a_star_and_the_rest_by_score()
    {
        test.Settings.Current = test.Settings.Current with { RecommendationsCount = 6 };
        test.Places.Add([.. Enumerable.Range(0, 5).Select(i => Fitting($"Fort {i}", 10_000 + i, 10_000 + i, ["history"], at: Point(20, i * 72)))]);
        test.Places.Add([.. Enumerable.Range(0, 5).Select(i => Fitting($"Sight {i}", 90_000, 90_000, ["nature"], at: Point(30, 36 + (i * 72))))]);

        Fly("history");
        test.Guide.CurrentGuideBook();
        var shown = test.Guide.CurrentMap().Recommendations;

        Assert.Equal(["Fort 2", "Fort 3", "Fort 4"], shown.Where(sight => sight.Tour).Select(sight => sight.Name).Order());
        Assert.Equal(3, shown.Count(sight => sight.Name.StartsWith("Sight") && !sight.Tour));
    }
}
