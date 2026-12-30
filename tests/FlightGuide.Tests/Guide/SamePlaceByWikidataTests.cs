using FlightGuide.Core.Domain.Filters;
using FlightGuide.Data;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>
/// A map place and a Wikipedia article with the same Wikidata number are one place, whatever their names: the map place gets
/// the article's fame and is listed once. Without numbers it goes by the same name, as before.
/// </summary>
public class SamePlaceByWikidataTests
{
    private static readonly FilterCatalog Catalog = FilterCatalogFile.Load();
    private readonly TestGuide test = new();

    private List<string> AroundAt(string step)
    {
        test.Fly(Sample(Start, track: 0.0));
        test.Settings.Filters = Catalog.Resolve(new SavedFilterChoices(null, step, SavedFilterChoices.Nothing.MyTours));
        return test.Names(test.Guide.CurrentGuideBook().Around).ToList();
    }

    [Fact]
    public void The_same_number_joins_places_with_different_names()
    {
        test.Places.Add(
            MapPlace("a", "Arnhem", "place city", Point(0.5, 90)) with { Wikidata = "Q1310" },
            WikipediaPlace("b", "Gemeente Arnhem", "Wikipedia landmark", Point(0.6, 90), score: 150_000, broad: true) with { Wikidata = "Q1310" });

        Assert.Equal(["Arnhem"], AroundAt("famous"));                   // famous through the article, though the names differ
    }

    [Fact]
    public void A_place_with_another_number_does_not_take_the_fame_of_a_namesake()
    {
        test.Places.Add(
            MapPlace("a", "Oosterbeek", "place hamlet", Point(0.5, 90)) with { Wikidata = "Q111" },
            WikipediaPlace("b", "Oosterbeek", "Wikipedia landmark", Point(0.6, 90), score: 150_000, broad: true) with { Wikidata = "Q222" });

        AroundAt("famous");
        Assert.Equal(["Wikipedia landmark"], test.Guide.CurrentGuideBook().Around!.Select(place => place.Type));      // the article itself, not the hamlet
    }

    [Fact]
    public void Without_numbers_the_same_name_still_joins()
    {
        test.Places.Add(
            MapPlace("a", "Big River", "waterway river", Point(0.5, 90)),
            WikipediaPlace("b", "Big River", "Wikipedia landmark", Point(0.6, 90), score: 150_000, broad: true) with { Wikidata = "Q333" });

        Assert.Equal(["Big River"], AroundAt("famous"));
    }

    [Fact]
    public void A_map_place_and_its_article_are_listed_once()
    {
        test.Places.Add(
            MapPlace("a", "Arnhem", "place city", Point(0.5, 90)) with { Wikidata = "Q1310" },
            WikipediaPlace("b", "Gemeente Arnhem", "Wikipedia city", Point(0.6, 90), score: 150_000) with { Wikidata = "Q1310" });

        Assert.Single(AroundAt("everything"));
    }

    [Theory]
    [InlineData(4.9, true)]
    [InlineData(5.1, false)]                                   // the Arc de Triomphe of a miniature park is not the one in Paris
    public void A_namesake_without_a_number_only_joins_close_by(double apartNm, bool joins)
    {
        test.Places.Add(
            MapPlace("a", "Big Arch", "tourism attraction", Point(1, 0)),
            WikipediaPlace("b", "Big Arch", "Wikipedia landmark", Point(1 + apartNm, 0), score: 150_000, broad: true) with { Wikidata = "Q333" });

        AroundAt("famous");
        Assert.Equal(joins, test.Guide.CurrentGuideBook().EveryPlace().Any(place => place.Type == "tourism attraction"));
    }

    [Fact]
    public void A_long_line_joins_its_article_however_far_the_spot_of_the_article_is()
    {
        test.Places.Add(
            MapPlace("a", "Big River", "waterway river", Point(1, 0), Point(1.5, 0)),
            WikipediaPlace("b", "Big River", "Wikipedia landmark", Point(9, 0), score: 150_000, broad: true) with { Wikidata = "Q333" });

        AroundAt("famous");
        Assert.Contains(test.Guide.CurrentGuideBook().EveryPlace(), place => place.Type == "waterway river");
    }

    [Fact]
    public void Two_mountains_with_the_same_name_keep_their_own_fame()
    {
        test.Places.Add(
            MapPlace("a", "Black Horn", "natural peak", Point(1, 0)) with { Wikidata = "Q1" },
            WikipediaPlace("b", "Black Horn", "Wikipedia mountain", Point(1, 0), score: 10) with { Wikidata = "Q1" },
            WikipediaPlace("c", "Black Horn", "Wikipedia mountain", Point(9, 0), score: 150_000) with { Wikidata = "Q2" });

        AroundAt("famous");
        Assert.DoesNotContain(test.Guide.CurrentGuideBook().EveryPlace(), place => place.Type == "natural peak");
    }
}
