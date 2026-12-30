using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>Which places make it into the guide book: notable first, room per source, fame, hidden places.</summary>
public class PlaceSelectionTests
{
    private readonly TestGuide test = new();

    private List<string> AroundWith(int fromMap, int fromWikipedia, bool notableFirst = true, ListSizes? sizes = null)
    {
        test.Settings.Current = new GuideSettings
        {
            NotableFirst = notableFirst,
            PlacesPerSource = new PlacesPerSource(fromMap, fromWikipedia),
            ListSizes = sizes ?? new ListSizes(0, 0, 1, 0),                 // just the one list, to keep it simple
        };
        return test.Names(test.Guide.CurrentGuideBook().Around).ToList();
    }

    private void FlyNorthWith(params Place[] places)
    {
        test.Places.Add(places);
        test.Fly(Sample(Start, track: 0.0));
    }

    [Fact]
    public void The_highest_score_comes_first_when_the_room_is_small()
    {
        FlyNorthWith(
            WikipediaPlace("a", "Small Station", "Wikipedia landmark", Point(0.5, 90), score: 900),
            WikipediaPlace("b", "Big Cathedral", "Wikipedia landmark", Point(2.0, 90), score: 60000),
            MapPlace("c", "Some Hamlet", "place hamlet", Point(1.0, 90)));

        Assert.Equal(["Big Cathedral"], AroundWith(0, 1));
        Assert.Equal(["Small Station"], AroundWith(0, 1, notableFirst: false));
        Assert.Equal(["Some Hamlet", "Big Cathedral"], AroundWith(1, 1));           // listed closest first
        Assert.Equal(["Small Station", "Some Hamlet", "Big Cathedral"], AroundWith(5, 5));
    }

    [Fact]
    public void Lists_keep_their_proportions_when_the_room_grows()
    {
        FlyNorthWith(Enumerable.Range(0, 60).Select(i => MapPlace($"p{i}", $"Place {i}", "place hamlet", Point(0.5 + i / 100.0, 90))).ToArray());

        var around = AroundWith(48, 0, sizes: new GuideSettings().ListSizes);

        Assert.Equal(16, around.Count);                // twice the 8 for 24 places
    }

    [Fact]
    public void Room_one_source_leaves_empty_goes_to_the_other()
    {
        FlyNorthWith(OneArticleAndTenHamlets());

        var names = AroundWith(3, 3);

        Assert.Equal(6, names.Count);                  // the total never grows
        Assert.Contains("Old Church", names);
    }

    [Fact]
    public void A_source_set_to_zero_gets_nothing()
    {
        FlyNorthWith(OneArticleAndTenHamlets());

        Assert.Equal(["Old Church"], AroundWith(0, 3));
    }

    [Fact]
    public void A_sources_own_room_comes_first()
    {
        FlyNorthWith(OneArticleAndTenHamlets());
        test.Places.Add(Enumerable.Range(0, 3).Select(i => WikipediaPlace($"w{i}", $"Museum {i}", "Wikipedia museum", Point(1.5, 180))).ToArray());
        test.LookAround();

        var names = AroundWith(3, 3);

        Assert.Equal(3, names.Count(name => name.StartsWith("Hamlet")));          // no more spare room for the map
    }

    [Fact]
    public void Hidden_places_are_left_out()
    {
        FlyNorthWith(
            WikipediaPlace("a", "Rabobank", "Wikipedia company", Point(0.5, 90)),
            WikipediaPlace("b", "Dom Tower", "Wikipedia landmark", Point(0.6, 90)));
        test.Settings.Current = new GuideSettings { HiddenPlaces = [new HiddenPlace("rabobank")] };

        Assert.Equal(["Dom Tower"], test.Names(test.Guide.CurrentGuideBook().Around));
    }

    [Fact]
    public void A_tracked_place_is_seen_from_where_the_plane_is_now()
    {
        FlyNorthWith(WikipediaPlace("a", "Hogg Rock", "Wikipedia landmark", Point(3.0, 30)));
        var place = new ListedPlace { Name = "Hogg Rock" };

        var before = test.Guide.SeenNow(place)!;
        test.Guide.Update(Sample(Point(5.0, 0), track: 0.0));
        var after = test.Guide.SeenNow(place)!;

        Assert.Equal(("ahead on the right", 3.0), (before.Side!, before.DistNm!.Value));
        Assert.Equal(("behind on the right", 2.8), (after.Side!, after.DistNm!.Value));
    }

    [Fact]
    public void The_number_counts_before_the_name_and_the_nearest_spot_of_the_place()
    {
        FlyNorthWith(
            MapPlace("m", "Domkerk", "building church", Point(2.0, 90)) with { Wikidata = "Q1" },
            WikipediaPlace("a", "St. Martin's Cathedral", "Wikipedia landmark", Point(4.0, 90)) with { Wikidata = "Q1" },
            MapPlace("o", "Domkerk", "building church", Point(1.0, 270)) with { Wikidata = "Q2" });

        var seen = test.Guide.SeenNow(new ListedPlace { Name = "Domkerk", Wikidata = "Q1" })!;

        Assert.Equal(("right", 2.0), (seen.Side!, seen.DistNm!.Value));
    }

    [Fact]
    public void A_place_that_is_not_tracked_or_without_a_flight_is_not_seen()
    {
        var place = new ListedPlace { Name = "Oregon" };
        Assert.Null(test.Guide.SeenNow(place));

        FlyNorthWith(WikipediaPlace("a", "Hogg Rock", "Wikipedia landmark", Point(3.0, 30)));

        Assert.Null(test.Guide.SeenNow(place));
    }

    /// <summary>Ten hamlets and one article around you.</summary>
    private static Place[] OneArticleAndTenHamlets()
    {
        var hamlets = Enumerable.Range(0, 10).Select(i => MapPlace($"h{i}", $"Hamlet {i}", "place hamlet", Point(0.5 + i / 10.0, 90)));
        return [.. hamlets, WikipediaPlace("w", "Old Church", "Wikipedia landmark", Point(1.0, 270))];
    }
}
