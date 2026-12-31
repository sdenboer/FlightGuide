using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Web;

/// <summary>The page's map shows the places of the guide book, each with its filter and spot.</summary>
public class MapMarkersTests
{
    private readonly TestGuide test = new();

    [Fact]
    public void The_map_has_the_places_of_the_guide_book_with_their_filter_and_spot()
    {
        var mine = Point(1.0, 60);
        test.Places.Add(
            new Place("a", "Lone Peak", "natural peak", PlaceSource.Map, "peaks", [mine], HasWikipediaArticle: false),
            WikipediaPlace("c", "Dom Tower", "Wikipedia landmark", Point(1.5, 300)));

        test.Guide.Update(Sample(Start, track: 0.0));
        test.LookAround();
        var guideBook = test.Guide.CurrentGuideBook();
        var map = test.Guide.CurrentMap();

        Assert.Equal(test.Names(guideBook.Around).Order(), map.Places.Select(place => place.Name).Order());
        var peak = map.Places.Single(place => place.Name == "Lone Peak");
        Assert.Equal("around", peak.List);
        Assert.Equal("peaks", peak.Filter);
        Assert.False(peak.Wikipedia);
        Assert.Equal(mine.Latitude, peak.Lat, 4);
        Assert.All(map.Places.Where(place => place.Name == "Dom Tower"), place => Assert.True(place.Wikipedia));
        Assert.NotNull(map.Ranges);
    }

    [Fact]
    public void The_map_has_the_flight_plan()
    {
        FlyWithAPlan();

        Assert.Equal([Start, Point(30, 90)], test.Guide.CurrentMap().FlightPlan);
    }

    [Fact]
    public void Another_flight_does_not_have_the_old_flight_plan()
    {
        FlyWithAPlan();

        test.Guide.Update(Sample(Point(50, 0), track: 0.0));

        Assert.Empty(test.Guide.CurrentMap().FlightPlan);
    }

    [Fact]
    public void The_flight_plan_is_gone_once_the_sim_has_stopped()
    {
        FlyWithAPlan();

        test.Guide.SimNotRunning("sim not running");
        test.Guide.Update(Sample(Start, track: 0.0));

        Assert.Empty(test.Guide.CurrentMap().FlightPlan);
    }

    private void FlyWithAPlan()
    {
        test.Guide.Update(Sample(Start, track: 0.0));
        test.Guide.SetFlightPlan([Start, Point(30, 90)], next: 1);
    }

    [Fact]
    public void Without_a_flight_the_map_is_empty()
    {
        Assert.Empty(test.Guide.CurrentMap().Places);
        Assert.Null(test.Guide.CurrentMap().Lat);
    }
}
