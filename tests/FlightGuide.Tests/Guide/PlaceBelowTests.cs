using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>On a lake whose article is one spot, 6 nm to the north: the lake is right below you, not 6 nm away.</summary>
public class PlaceBelowTests
{
    private const string Lake = "Harrison Lake";

    private readonly TestGuide test = new();

    private void FlyOverTheLake(string mapName = Lake, bool hasArticle = true)
    {
        test.Settings.Current = test.Settings.Current with { GuideMode = "api" };
        var shore = new[] { Point(8, 315), Point(8, 45), Point(8, 135), Point(8, 225), Point(8, 315) };
        test.Places.Add(MapPlace("m", mapName, "natural water", shore) with { Wikidata = "Q1", HasWikipediaArticle = hasArticle });
        if (hasArticle)
        {
            test.Places.Add(WikipediaPlace("a", Lake, "Wikipedia waterbody", Point(6, 0), score: 60000) with { Wikidata = "Q1" });
        }

        test.Fly(Sample(Start, track: 90.0));
    }

    private string TextsFor(string question)
    {
        var facts = new PlaceFacts(
            test.Guide, test.Places, test.Articles, test.Settings, new ActivityLog(test.Clock, new ListLogWriter()), test.Clock);
        for (var step = 0; step < 5; step++)
        {
            facts.Step();
        }

        return facts.ForQuestion(test.Guide.CurrentGuideBook(), question, "");
    }

    [Theory]
    [InlineData(Lake)]
    [InlineData("Lac Harrison")]                                     // the Wikidata number makes it the same place
    public void The_text_of_the_lake_below_comes_first_as_right_below(string mapName)
    {
        FlyOverTheLake(mapName);

        Assert.StartsWith($"{mapName} (right below): About {Lake}.", TextsFor("Tell me something about the lake."));
    }

    [Fact]
    public void The_lake_below_stays_on_the_page_and_the_guide_book_names_it_only_as_below()
    {
        FlyOverTheLake();

        var guideBook = test.Guide.CurrentGuideBook();
        var json = PageJson.Of(guideBook)!.ToJsonString(PageJson.Options);

        Assert.DoesNotContain(Lake, test.Names(guideBook.Recommendations));
        Assert.Contains(test.Guide.CurrentMap().Recommendations, sight => sight.Name == Lake);
        Assert.Contains("\"below\":{\"water\":\"Harrison Lake\"}", json);
        Assert.DoesNotContain("placesBelow", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("places_below", json);
        Assert.Null(guideBook.WithoutPlaces().PlacesBelow);
    }

    [Fact]
    public void What_is_below_without_an_article_adds_nothing()
    {
        FlyOverTheLake(hasArticle: false);

        Assert.Null(test.Guide.CurrentGuideBook().PlacesBelow);
        Assert.Equal("", TextsFor("Tell me something about the lake."));
    }

    [Theory]
    [InlineData("a")]                                                // the article, from the recommendations
    [InlineData("m")]                                                // the outline on the map
    [InlineData("another")]                                          // by its name
    public void The_button_on_the_lake_says_right_below(string id)
    {
        FlyOverTheLake();
        var spot = Point(6, 0);

        var seen = test.Guide.PlaceNow(new MapMarker(Lake, "natural water", MarkerLists.Recommendations, null, Wikipedia: true, spot.Latitude, spot.Longitude, id))!;

        Assert.Equal((Sides.RightBelow, 0.0), (seen.Side!, seen.DistNm!.Value));
        Assert.Null(seen.Clock);
    }

    [Theory]
    [InlineData(0.0, true, true)]                                    // floating on it
    [InlineData(8.1, true, null)]                                    // parked beside it
    [InlineData(0.0, false, null)]                                   // flying over it
    public void Only_on_the_ground_inside_the_outline_you_are_on_the_water(double northNm, bool onGround, bool? expected)
    {
        FlyOverTheLake();
        test.Fly(Sample(Point(northNm, 0), track: 90.0) with { OnGround = onGround });

        var guideBook = test.Guide.CurrentGuideBook();

        Assert.Equal(expected, guideBook.OnWater);
        Assert.Equal(expected, guideBook.WithoutPlaces().OnWater);
    }
}
