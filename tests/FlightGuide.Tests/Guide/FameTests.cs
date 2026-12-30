using FlightGuide.Core.Domain.Filters;
using FlightGuide.Data;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>A famous castle, a local club, a hamlet without an article and a river with one, all around you.</summary>
public class FameTests
{
    private static readonly FilterCatalog Catalog = FilterCatalogFile.Load();
    private readonly TestGuide test = new();

    public FameTests()
    {
        test.Places.Add(
            WikipediaPlace("a", "Famous Castle", "Wikipedia landmark", Point(0.5, 90), score: 150_000),
            WikipediaPlace("b", "Local Club", "Wikipedia article", Point(0.7, 90), score: 2_000),
            MapPlace("c", "Tiny Hamlet", "place hamlet", Point(1.0, 90)),
            MapPlace("d", "Big River", "waterway river", Point(1.2, 90)) with { HasWikipediaArticle = true },
            WikipediaPlace("e", "Big River", "Wikipedia river", Point(1.2, 91), score: 40_000));
        test.Fly(Sample(Start, track: 0.0));
    }

    private List<string> AroundAt(string step)
    {
        test.Settings.Filters = Catalog.Resolve(new SavedFilterChoices(null, step, SavedFilterChoices.Nothing.MyTours));
        return test.Names(test.Guide.CurrentGuideBook().Around).ToList();
    }

    [Fact]
    public void Everything_shows_everything()
    {
        Assert.Equal(["Famous Castle", "Local Club", "Tiny Hamlet", "Big River"], AroundAt("everything"));
    }

    [Fact]
    public void Local_drops_little_known_articles_but_keeps_the_map()
    {
        Assert.Equal(["Famous Castle", "Tiny Hamlet", "Big River"], AroundAt("local"));
    }

    [Fact]
    public void National_needs_a_score_of_30_000_and_leaves_out_the_map_without_an_article()
    {
        Assert.Equal(["Famous Castle", "Big River"], AroundAt("national"));
    }

    [Fact]
    public void Famous_needs_100_000()
    {
        Assert.Equal(["Famous Castle"], AroundAt("famous"));
    }

    [Fact]
    public void The_steps_have_the_minimums_of_fame_json_and_a_tour_place_needs_one_step_less()
    {
        Assert.Equal(
            [new(0, 0, true), new(5_000, 0, true), new(30_000, 5_000, false), new(100_000, 30_000, false)],
            Catalog.Resolve(SavedFilterChoices.Nothing).Steps!);
    }

    [Fact]
    public void A_town_that_people_visit_is_listed_and_an_ordinary_one_never_is()
    {
        test.Places.Add(
            MapPlace("g", "Giethoorn", "place village", Point(1.1, 90)) with { Wikidata = "Q1" },
            WikipediaPlace("g2", "Giethoorn (village)", "Wikipedia city", Point(1.1, 90), score: 150_000, kind: "town") with { Wikidata = "Q1" },
            MapPlace("r", "Rotterdam", "place city", Point(1.3, 90)) with { Wikidata = "Q2" },
            WikipediaPlace("r2", "Rotterdam", "Wikipedia city", Point(1.3, 90), score: 330_000, kind: "town") with { Wikidata = "Q2", OrdinaryTown = true },
            WikipediaPlace("p", "Paris", "Wikipedia city", Point(1.4, 90), score: 900_000, kind: "town") with { OrdinaryTown = true },         // a world city neither
            MapPlace("n", "No Article Town", "place town", Point(1.5, 90)));
        test.LookAround();

        foreach (var step in new[] { "everything", "famous" })
        {
            var around = AroundAt(step);
            Assert.Contains("Giethoorn", around);
            Assert.DoesNotContain(around, name => name is "Rotterdam" or "Paris" or "No Article Town");
        }
    }

    [Fact]
    public void The_nearest_town_stays_whatever_the_step()
    {
        test.Places.Add(MapPlace("t", "Small Town", "place town", Point(1.5, 90)));
        test.LookAround();
        AroundAt("famous");

        Assert.Equal("Small Town", test.Guide.CurrentGuideBook().NearestTown!.Name);
    }
}
