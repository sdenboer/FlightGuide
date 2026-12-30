using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>What the guide knows about a place in the guide book: one fact, the year, how well known it is and whether it fits the tour.</summary>
public class RicherGuideBookTests
{
    private readonly TestGuide test = new();

    private JsonObject Around(string name, string tour = "history")
    {
        test.Settings.Filters = TempData.Catalog.Resolve(new SavedFilterChoices(tour, "everything", SavedFilterChoices.Nothing.MyTours));
        test.Fly(Sample(Start, track: 0));
        var guideBook = PageJson.Of(test.Guide.CurrentGuideBook())!;
        return guideBook["around"]!.AsArray().Select(place => place!.AsObject()).Single(place => (string)place["name"]! == name);
    }

    private static Place Article(double score) =>
        WikipediaPlace("a", "Old Fort", "Wikipedia landmark", Point(1, 90), score, broad: true) with { Wikidata = "Q1" };

    [Fact]
    public void The_article_tells_about_the_place()
    {
        test.Places.Add(Article(40_000) with { Description = "fort in Utah", Year = 1850, TourScore = 40_000, Tours = ["history"] });

        var place = Around("Old Fort");

        Assert.Equal(("fort in Utah", 1850, "national", true),
            ((string)place["about"]!, (int)place["year"]!, (string)place["fame"]!, (bool)place["fits_tour"]!));
        Assert.False(place.ContainsKey("wikidata"));
    }

    [Theory]
    [InlineData(100_000, "famous")]
    [InlineData(30_000, "national")]
    [InlineData(5_000, "local")]
    public void Fame_goes_by_the_normal_score(double score, string expected)
    {
        test.Places.Add(Article(score));

        Assert.Equal(expected, (string?)Around("Old Fort")["fame"]);
    }

    [Fact]
    public void What_there_is_nothing_to_say_about_is_left_out()
    {
        test.Places.Add(Article(4_000));

        Assert.All(new[] { "about", "year", "fame", "fits_tour" }, field => Assert.False(Around("Old Fort").ContainsKey(field)));
    }

    [Fact]
    public void A_map_place_takes_it_from_its_article()
    {
        test.Places.Add(
            new Place("m", "The Fort", "historic fort", PlaceSource.Map, "castles", [Point(1, 90)], HasWikipediaArticle: true, Wikidata: "Q1"),
            Article(40_000) with { Description = "fort in Utah" });

        var place = Around("The Fort");

        Assert.Equal(("fort in Utah", "national"), ((string)place["about"]!, (string)place["fame"]!));
    }
}
