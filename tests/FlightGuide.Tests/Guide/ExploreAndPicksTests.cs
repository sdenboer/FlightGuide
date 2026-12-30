using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.Guide;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Settings;
using FlightGuide.Tests.Fakes;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>
/// Exploring by scrolling the map: your ticked places in view, more of them as you zoom in, none of them in the guide book. A place you
/// add to the guide book goes to "Your picks", for the guide too; taking it off puts it back where it was, and it is not hidden.
/// </summary>
public class ExploreAndPicksTests
{
    private static readonly MapBox AllAround = EarthMath.BoxAround([Start], 30);

    /// <summary>Everything, Local, National and Famous, as they are now.</summary>
    private static readonly FameThreshold[] Steps =
        [new(0, 0, true), new(5_000, 0, true), new(30_000, 5_000, false), new(100_000, 30_000, false)];

    private static readonly FameThreshold National = Steps[2];

    private readonly TestGuide test = new();
    private readonly SettingsEditor editor;

    public ExploreAndPicksTests()
    {
        editor = new SettingsEditor(test.Settings, new FakeSecretStore(), FakeModelCatalog.NoChoices);
        test.Settings.Filters = new ActiveFilters(
            new Dictionary<string, bool> { ["castles"] = true, ["villages"] = true, ["w_landmark"] = true, ["w_city"] = true },
            "History", National, Steps);
        test.Places.Add(
            Castle("c1", "Big Castle", Point(10, 0), "Q1"),
            Article("a1", "Big Castle (article)", "landmark", Point(10, 0), 60_000, "Q1"),
            Castle("c2", "Small Castle", Point(12, 90), "Q2"),
            Article("a2", "Small Castle (article)", "landmark", Point(12, 90), 12_000, "Q2"),
            Article("a3", "Famous Monument", "landmark", Point(15, 180), 150_000, "Q3"),
            Article("a4", "Some Town", "city", Point(8, 270), 200_000, "Q4"),
            new Place("v1", "Little Village", "place village", PlaceSource.Map, "villages", [Point(5, 45)], HasWikipediaArticle: false),
            Castle("c5", "Nearby Castle", Point(1, 90), "Q5"),
            Article("a5", "Nearby Castle (article)", "landmark", Point(1, 90), 70_000, "Q5"));
    }

    private static Place Castle(string id, string name, LatLon at, string wikidata) =>
        new(id, name, "historic castle", PlaceSource.Map, "castles", [at], HasWikipediaArticle: true, Wikidata: wikidata);

    private static Place Article(string id, string name, string type, LatLon at, double score, string wikidata) =>
        new(id, name, $"Wikipedia {type}", PlaceSource.Wikipedia, type == "city" ? "w_city" : "w_landmark", [at], HasWikipediaArticle: true,
            Wikidata: wikidata, Kind: type == "city" ? PlaceKind.Town : PlaceKind.Sight, Score: score, HasBroadType: type == "landmark");

    private List<string> Explored(int zoom) => [.. test.Guide.Explore(AllAround, zoom).Select(marker => marker.Name).Order()];

    [Fact]
    public void Zoomed_in_it_shows_your_ticked_sights_at_your_fame_step()
    {
        // The castle by its map name (with its article's fame), the monument by its article; no towns or villages (the tiles show them).
        Assert.Equal(["Big Castle", "Famous Monument", "Nearby Castle"], Explored(zoom: 12));
    }

    [Fact]
    public void Zoomed_out_only_the_famous_ones_and_further_out_nothing()
    {
        Assert.Equal(["Famous Monument"], Explored(zoom: 9));
        Assert.Empty(Explored(zoom: 7));
    }

    [Fact]
    public void Zoomed_in_close_one_step_less_famous_also_shows()
    {
        Assert.Contains("Small Castle", Explored(zoom: 13));                 // 12,000: Local, one step under National
    }

    [Fact]
    public void A_selected_place_is_seen_from_the_plane_by_its_id()
    {
        test.Fly(Sample(Start, track: 0));

        var castle = test.Guide.PlaceNow(new MapMarker("", "", MarkerLists.Around, null, Wikipedia: false, 0, 0, Id: "c5"))!;

        Assert.Equal(("Nearby Castle", "Q5", true, "right", 3), (castle.Name, castle.Wikidata, castle.Wikipedia, castle.Side, castle.Clock));
    }

    [Fact]
    public void A_place_far_from_your_route_is_what_its_marker_says()
    {
        test.Fly(Sample(Start, track: 0));
        var spot = Point(80, 90);

        var castle = test.Guide.PlaceNow(new MapMarker("Far Castle", "historic castle", MarkerLists.Explore, "castles", Wikipedia: true,
            spot.Latitude, spot.Longitude, Id: "unknown", Description: "A castle far away", Wikidata: "Q9"))!;

        Assert.Equal(("Far Castle", "Q9", true, "right", "A castle far away"), (castle.Name, castle.Wikidata, castle.Wikipedia, castle.Side, castle.About));
        Assert.Equal(80, castle.DistNm!.Value, tolerance: 0.5);
    }

    [Fact]
    public void A_place_to_explore_knows_the_number_of_its_article() =>
        Assert.Equal("Q1", test.Guide.Explore(AllAround, zoom: 12).Single(marker => marker.Name == "Big Castle").Wikidata);

    [Fact]
    public void Visible_nearby_is_yours_within_limits()
    {
        Assert.Equal((40.0, 8), (test.Settings.Current.RecommendationsNm, test.Settings.Current.RecommendationsCount));

        editor.Save(now => now with { RecommendationsNm = 55, RecommendationsCount = 12 });
        Assert.Equal((55.0, 12), (test.Settings.Current.RecommendationsNm, test.Settings.Current.RecommendationsCount));

        editor.Save(now => now with { RecommendationsNm = 5000, RecommendationsCount = 0 });
        Assert.Equal((100.0, 1), (test.Settings.Current.RecommendationsNm, test.Settings.Current.RecommendationsCount));

        editor.Save(now => now with { RecommendationsNm = 0.2, RecommendationsCount = 99 });
        Assert.Equal((1.0, 20), (test.Settings.Current.RecommendationsNm, test.Settings.Current.RecommendationsCount));

        editor.Save(now => now);                                          // nothing sent: as it was
        Assert.Equal((1.0, 20), (test.Settings.Current.RecommendationsNm, test.Settings.Current.RecommendationsCount));
    }

    [Fact]
    public void The_zoom_steps_come_from_the_fame_steps()
    {
        Assert.Equal(Steps[1], ExploreArea.BarAt(13, National, Steps));                         // one step looser is Local
        Assert.Equal(National, ExploreArea.BarAt(12, National, Steps));
        Assert.Equal(Steps[3], ExploreArea.BarAt(9, National, Steps));                          // zoomed out: Famous
        Assert.Equal(new FameThreshold(200_000, 60_000, false), ExploreArea.BarAt(8, National, Steps));
        Assert.Equal(Steps[0], ExploreArea.BarAt(13, Steps[1], Steps));
        Assert.Equal(Steps[0], ExploreArea.BarAt(13, Steps[0], Steps));                         // Everything has no looser step
        FameThreshold[] otherCatalog = [new(0, 0, true), new(7_000, 0, true), new(12_000, 7_000, false), new(40_000, 12_000, false)];
        Assert.Equal(otherCatalog[1], ExploreArea.BarAt(13, otherCatalog[2], otherCatalog));
    }

    [Fact]
    public void A_bank_never_shows_unless_a_map_place_of_the_tour_stands_for_it()
    {
        test.Places.Add(
            Article("h1", "Some Bank", "landmark", Point(6, 300), 0, "Q10") with { Kind = PlaceKind.No },
            Article("h2", "Grand Old Hotel", "landmark", Point(7, 300), 9_000, "Q11"),
            Castle("h2map", "Grand Old Castle Hotel", Point(7, 300), "Q11"));                          // a castle on the map: under that name

        var explored = Explored(zoom: 13);

        Assert.DoesNotContain("Some Bank", explored);
        Assert.Contains("Grand Old Castle Hotel", explored);
        Assert.DoesNotContain("Grand Old Hotel", explored);
    }

    [Fact]
    public void An_event_of_the_tour_shows_with_its_year_and_what_it_was()
    {
        test.Settings.Filters = test.Settings.Filters with
        {
            Tags = ["military"],
        };
        test.Places.Add(new Place("e1", "Siege of Somewhere", "Wikipedia event", PlaceSource.Wikipedia, "w_ev_war", [Point(9, 200)],
            HasWikipediaArticle: true, Kind: PlaceKind.No, TourScore: 12_000, Tours: ["military"], Wikidata: "Q20", Description: "siege in the Franco-Dutch War", Year: 1672));

        var siege = test.Guide.Explore(AllAround, 12).Single(marker => marker.Name == "Siege of Somewhere");

        Assert.Equal(("w_ev_war", 1672, "siege in the Franco-Dutch War"), (siege.Filter, siege.Year, siege.Description));
    }

    [Fact]
    public void A_map_place_gets_its_article_s_line_about_it()
    {
        test.Places.WikipediaPlaces[0] = test.Places.WikipediaPlaces[0] with { Description = "castle in Utah" };

        Assert.Equal("castle in Utah", test.Guide.Explore(AllAround, 12).Single(marker => marker.Name == "Big Castle").Description);
    }

    [Fact]
    public void The_heading_to_fly_is_magnetic_with_the_sim_s_variation_and_true_without()
    {
        var plane = Sample(Start, track: 0);

        Assert.Equal("320°T", plane.HeadingToFly(320));
        Assert.Equal("318°", (plane with { MagneticVariationDegrees = 2 }).HeadingToFly(320));     // 2 degrees east
        Assert.Equal("005°", (plane with { MagneticVariationDegrees = -3 }).HeadingToFly(2));      // 3 degrees west
        Assert.Equal("360°", (plane with { MagneticVariationDegrees = 358 }).HeadingToFly(358));   // 358 is 2 degrees west too
        Assert.Equal("360°T", plane.HeadingToFly(0.2));
    }

    [Fact]
    public void Explore_markers_carry_the_place_id_to_pick_them()
    {
        var castle = test.Guide.Explore(AllAround, 12).Single(marker => marker.Name == "Big Castle");

        Assert.Equal(("c1", "explore", "castles"), (castle.Id, castle.List, castle.Filter));
    }

    [Fact]
    public void Explored_places_are_not_in_the_guide_book()
    {
        test.Fly(Sample(Start, track: 0));

        var guideBook = test.Guide.CurrentGuideBook();
        Assert.DoesNotContain("Famous Monument", test.Names(guideBook.AheadNow).Concat(test.Names(guideBook.AheadCourse)).Concat(test.Names(guideBook.Around)));
    }

    [Fact]
    public void A_pick_goes_to_your_picks_for_the_guide_wherever_it_is()
    {
        editor.SetPicked(new PickedPlace("a3", "Famous Monument", "Wikipedia landmark", "w_landmark", Point(15, 180).Latitude, Point(15, 180).Longitude, true), pick: true);

        test.Fly(Sample(Start, track: 0));

        var pick = test.Guide.CurrentGuideBook().YourPicks!.Single();
        Assert.Equal(("Famous Monument", 15.0, 6, "south", "180°T"), (pick.Name, pick.DistNm, pick.Clock, pick.Compass, pick.HdgToFly));
        Assert.Null(pick.EtaMin);                                            // behind you: no time to get there
        Assert.Equal("a3", test.Guide.CurrentMap().Picks.Single().Id);
        Assert.Contains(test.Guide.CurrentMap().Places, marker => marker.List == "your_picks" && marker.Id == "a3");
        Assert.DoesNotContain(test.Guide.Explore(AllAround, 12), marker => marker.Id == "a3");
    }

    [Fact]
    public void A_pick_has_the_line_about_it_on_the_page()
    {
        test.Places.Add(new Place(
            "a9", "Old Fort", "Wikipedia landmark", PlaceSource.Wikipedia, "w_landmark", [Point(5, 90)], HasWikipediaArticle: true,
            Language: "en", Description: "Fort in Utrecht, Netherlands", Kind: PlaceKind.Sight, Score: 150_000));
        editor.SetPicked(new PickedPlace("a9", "Old Fort", "Wikipedia landmark", "w_landmark", Point(5, 90).Latitude, Point(5, 90).Longitude, true), pick: true);

        test.Fly(Sample(Start, track: 0));

        Assert.Equal("Fort in Utrecht, Netherlands", test.Guide.CurrentGuideBook().YourPicks!.Single().About);
        Assert.Equal("Fort in Utrecht, Netherlands", test.Guide.CurrentMap().Picks.Single().About);
        Assert.Equal("Fort in Utrecht, Netherlands", test.Guide.CurrentMap().Places.Single(marker => marker.Id == "a9").Description);
    }

    [Fact]
    public void A_pick_keeps_the_line_it_was_picked_with_when_no_lookup_finds_it()
    {
        editor.SetPicked(new PickedPlace("a8", "Far Mill", "Wikipedia landmark", "w_landmark", 1, 2, true, "Mill in Utrecht, Netherlands"), pick: true);

        test.Fly(Sample(Start, track: 0));

        Assert.Null(test.Guide.CurrentGuideBook().YourPicks!.Single().About);
        Assert.Equal("Mill in Utrecht, Netherlands", test.Guide.CurrentMap().Picks.Single().About);
    }

    [Fact]
    public void A_pick_ahead_has_a_time_to_get_there()
    {
        editor.SetPicked(new PickedPlace("c1", "Big Castle", "historic castle", "castles", Point(10, 0).Latitude, Point(10, 0).Longitude, true), pick: true);

        test.Fly(Sample(Start, track: 0, speedKnots: 120));

        Assert.Equal(5, test.Guide.CurrentGuideBook().YourPicks!.Single().EtaMin);   // 10 nm at 120 knots
    }

    [Fact]
    public void A_picked_place_leaves_the_other_lists_and_comes_back_when_taken_off_without_being_hidden()
    {
        test.Settings.Filters = test.Settings.Filters with { Fame = new FameThreshold(0, 0, MapWithoutArticle: true) };
        test.Fly(Sample(Start, track: 0));
        Assert.Contains("Nearby Castle", test.Names(test.Guide.CurrentGuideBook().Around));

        var nearby = new PickedPlace("c5", "Nearby Castle", "historic castle", "castles", Point(1, 90).Latitude, Point(1, 90).Longitude, true);
        editor.SetPicked(nearby, pick: true);
        test.Fly(Sample(Start, track: 0));
        Assert.DoesNotContain("Nearby Castle", test.Names(test.Guide.CurrentGuideBook().Around));
        Assert.Equal(["Nearby Castle"], test.Names(test.Guide.CurrentGuideBook().YourPicks));

        editor.SetPicked(nearby, pick: false);
        test.Fly(Sample(Start, track: 0));
        Assert.Contains("Nearby Castle", test.Names(test.Guide.CurrentGuideBook().Around));
        Assert.Null(test.Guide.CurrentGuideBook().YourPicks);
        Assert.Empty(test.Settings.Current.HiddenPlaces);
    }

    [Fact]
    public void Picks_are_kept_by_id()
    {
        var one = new PickedPlace("x1", "Old Church", "building church", "churches", 1, 2, false);
        var other = new PickedPlace("x2", "Old Church", "building church", "churches", 3, 4, false);

        editor.SetPicked(one, pick: true);
        editor.SetPicked(other, pick: true);
        editor.SetPicked(one, pick: true);                                     // picked again: still once
        Assert.Equal(["x2", "x1"], test.Settings.Current.PickedPlaces.Select(pick => pick.Id));

        editor.SetPicked(other, pick: false);
        Assert.Equal(["x1"], test.Settings.Current.PickedPlaces.Select(pick => pick.Id));
    }
}
