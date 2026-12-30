using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Data;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>
/// Broad Wikipedia articles (landmark, building, no type) add a place to the guide book when Wikidata says they are something to see.
/// The others (a club, a bank) only give the map's place of the same name its fame and its story.
/// </summary>
public class FameOnlyArticleTests
{
    private static readonly FilterCatalog Catalog = FilterCatalogFile.Load();
    private readonly TestGuide test = new();

    public FameOnlyArticleTests()
    {
        test.Places.Add(
            MapPlace("a", "Open Air Museum", "tourism museum", Point(0.5, 90)),
            WikipediaPlace("b", "Open Air Museum", "Wikipedia landmark", Point(0.5, 90), score: 150_000, broad: true),
            WikipediaPlace("c", "Some Club", "Wikipedia building", Point(0.7, 90), score: 0, kind: "no", broad: true),
            WikipediaPlace("d", "Lonely Palace", "Wikipedia landmark", Point(0.9, 90), score: 120_000, broad: true),
            MapPlace("e", "Plain Hamlet", "place hamlet", Point(1.1, 90)));
        test.Fly(Sample(Start, track: 0.0));
    }

    private List<string> AroundAt(string step)
    {
        test.Settings.Filters = Catalog.Resolve(new SavedFilterChoices(null, step, SavedFilterChoices.Nothing.MyTours));
        return test.Names(test.Guide.CurrentGuideBook().Around).Order().ToList();
    }

    [Fact]
    public void A_broad_article_is_listed_on_its_own_when_it_is_something_to_see()
    {
        Assert.Equal(["Lonely Palace", "Open Air Museum", "Plain Hamlet"], AroundAt("everything"));
    }

    [Fact]
    public void The_map_place_gets_its_fame_from_the_broad_article()
    {
        Assert.Equal(["Lonely Palace", "Open Air Museum"], AroundAt("famous"));              // a hamlet without an article has no score
    }

    [Fact]
    public void The_map_place_still_has_its_story()
    {
        AroundAt("everything");

        var museum = test.Guide.CurrentGuideBook().Around!.Single(place => place.Name == "Open Air Museum");
        Assert.True(museum.Wikipedia);
    }

    [Fact]
    public void The_store_hands_over_every_article_for_its_fame_even_when_not_ticked()
    {
        using var data = new TempData();
        data.MakeWikipedia(
            (1, "Old Castle", Point(8, 0), "landmark", 40000),
            (2, "Some School", Point(8, 5), "edu", 3000),
            (3, "Big Hill", Point(9, 0), "mountain", 1000));
        var store = new SqlitePlaceStore(data.MapPath, data.WikipediaPath, FilterCatalogFile.Load());

        var places = store.WikipediaPlacesIn(EarthMath.BoxAround([Start], 20), new HashSet<string> { "w_mountain" });

        Assert.Equal(["Big Hill", "Old Castle", "Some School"], places.Select(place => place.Name).Order());
        Assert.True(places.Single(place => place.Name == "Old Castle").HasBroadType);
        Assert.False(places.Single(place => place.Name == "Big Hill").HasBroadType);
    }
}
