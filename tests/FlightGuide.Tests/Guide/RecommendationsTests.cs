using System.Text.Json;
using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Services.Guide;
using FlightGuide.Tests.Places;

namespace FlightGuide.Tests.Guide;

/// <summary>
/// Over Utrecht the places most worth a detour are in view, but never on the lists along your path. The page always shows them;
/// The guide gets them when the nose points at them, or when there is little else to say. Ordinary towns stay out, except world cities.
/// </summary>
public class RecommendationsTests
{
    private const string Town = PlaceKind.Town;
    private static readonly LatLon Utrecht = new(52.0907, 5.1214);

    private readonly TestGuide test = new();

    public RecommendationsTests()
    {
        AtFame("national");
        test.Places.Add(
            Article("rotterdam", "Rotterdam", new LatLon(51.9225, 4.4792), 332_769, Town, ordinary: true),
            Article("amsterdam", "Amsterdam", new LatLon(52.3728, 4.8936), 2_000_000, Town, ordinary: true),      // a world city
            Article("hague", "The Hague", new LatLon(52.0705, 4.3007), 600_000, Town),
            Article("arnhem", "Arnhem", new LatLon(51.9851, 5.8987), 110_000, Town, ordinary: true),
            Article("baarn", "Baarn", new LatLon(52.2117, 5.2878), 14_520, Town, ordinary: true),
            Article("loo", "Het Loo Palace", new LatLon(52.2342, 5.9458), 105_000),
            Article("kinderdijk", "Kinderdijk", new LatLon(51.8847, 4.6392), 149_785),
            Article("maeslant", "Maeslantkering", new LatLon(51.9553, 4.1639), 65_705),
            Article("small", "Small Castle", new LatLon(52.0, 5.4), 12_000),
            Article("bank", "Some Bank", new LatLon(52.0, 5.3), 0, PlaceKind.No));
    }

    private static Place Article(string id, string name, LatLon at, double score, string kind = PlaceKind.Sight, bool ordinary = false) =>
        new(id, name, "Wikipedia landmark", PlaceSource.Wikipedia, "w_landmark", [at], HasWikipediaArticle: true,
            Language: "en", Kind: kind, Score: score, OrdinaryTown: ordinary, HasBroadType: true);

    private void AtFame(string step, params string[] tags) =>
        test.Settings.Filters = Filters(step, tags);

    private static ActiveFilters Filters(string step, params string[] tags) =>
        TempData.Catalog.Resolve(SavedFilterChoices.Nothing with { Fame = step }) with { Tags = tags.Length > 0 ? tags : null };

    /// <summary>Three little places right around you: enough for the guide, without the famous ones all around.</summary>
    private void SomethingAround()
    {
        test.Places.Add(
            Article("v1", "Mill One", EarthMath.Project(Utrecht, 0, 1), 31_000),
            Article("v2", "Mill Two", EarthMath.Project(Utrecht, 120, 1.5), 31_000),
            Article("v3", "Mill Three", EarthMath.Project(Utrecht, 240, 2), 31_000));
    }

    private (GuideBook GuideBook, FlightMap Map) FlyOverUtrecht(double heading, double heightAboveGround = 1500)
    {
        test.Fly(new FlightReading(Utrecht.Latitude, Utrecht.Longitude, heightAboveGround, heightAboveGround, heading, heading, 120, OnGround: false));
        return (test.Guide.CurrentGuideBook(), test.Guide.CurrentMap());
    }

    private static List<string> Names(IEnumerable<ListedPlace>? list) => [.. (list ?? []).Select(place => place.Name)];

    private static List<string> Names(FlightMap map) => [.. map.Recommendations.Select(sight => sight.Name)];

    /// <summary>The picks from these places alone, for a plane over Utrecht heading east.</summary>
    private static RecommendationsResult PickFrom(IEnumerable<Place> places, int most, ActiveFilters filters, LatLon? from = null) =>
        Recommendations.Pick(
            new FlightReading((from ?? Utrecht).Latitude, (from ?? Utrecht).Longitude, 1500, 1500, 90, 90, 120, false),
            places, new FameFilter(filters, TestGuide.Rules), new HashSet<string>(), new PlacesLeftOut([]), aroundNm: 2.7, onTheWay: 10, radiusNm: 40, most);

    // ----- what is on the page
    [Fact]
    public void The_page_gets_the_line_about_a_place_and_nothing_when_there_is_none()
    {
        test.Places.Add(Article("haar", "De Haar Castle", new LatLon(52.1214, 4.9863), 124_124) with { Description = "Castle in Utrecht, Netherlands" });

        var sights = FlyOverUtrecht(90).Map.Recommendations;

        Assert.Equal("Castle in Utrecht, Netherlands", sights.Single(sight => sight.Name == "De Haar Castle").About);
        Assert.Null(sights.Single(sight => sight.Name == "Het Loo Palace").About);
    }

    [Fact]
    public void Heading_east_the_page_still_shows_what_is_behind_you()
    {
        SomethingAround();

        var (_, map) = FlyOverUtrecht(heading: 90);

        var hague = map.Recommendations.Single(sight => sight.Name == "The Hague");
        Assert.Equal(("west", 30.3, 6), (hague.Compass, hague.DistNm, hague.Clock));
        Assert.Contains(map.Places, marker => marker.Name == "The Hague" && marker.List == "recommendations");
    }

    [Theory]
    [InlineData("famous", new[] { "Amsterdam", "Het Loo Palace", "Kinderdijk", "The Hague" })]
    [InlineData("national", new[] { "Amsterdam", "Het Loo Palace", "Kinderdijk", "Maeslantkering", "The Hague" })]
    [InlineData("local", new[] { "Amsterdam", "Het Loo Palace", "Kinderdijk", "Maeslantkering", "Small Castle", "The Hague" })]
    [InlineData("everything", new[] { "Amsterdam", "Het Loo Palace", "Kinderdijk", "Maeslantkering", "Small Castle", "The Hague" })]
    public void They_follow_the_fame_step_and_leave_out_ordinary_towns_and_banks(string step, string[] expected)
    {
        AtFame(step);

        Assert.Equal(expected, Names(FlyOverUtrecht(heading: 90).Map).Order());
    }

    [Fact]
    public void Low_down_or_high_up_you_see_as_far_as_you_chose()
    {
        Assert.Contains("Kinderdijk", Names(FlyOverUtrecht(heading: 225, heightAboveGround: 300).Map));      // 22 nm
        Assert.Equal(40, Recommendations.RadiusNm(test.Settings.Current));

        test.Settings.Current = test.Settings.Current with { RecommendationsNm = 20 };

        var near = Names(FlyOverUtrecht(heading: 225, heightAboveGround: 10_000).Map);
        Assert.DoesNotContain("Kinderdijk", near);
        Assert.Contains("Amsterdam", near);                                  // 19 nm
    }

    [Fact]
    public void The_page_shows_as_many_as_you_chose_the_highest_scores()
    {
        test.Settings.Current = test.Settings.Current with { RecommendationsCount = 4 };

        // The Hague, Amsterdam, and with that half of them are towns.
        Assert.Equal(["Amsterdam", "Het Loo Palace", "Kinderdijk", "The Hague"], Names(FlyOverUtrecht(heading: 90).Map).Order());
    }

    [Fact]
    public void They_also_show_on_the_ground()
    {
        var timika = new LatLon(-4.5352, 136.8963);
        test.Places.Add(Article("puncak", "Puncak Jaya", new LatLon(-4.0789, 137.1583), 900_000));

        test.Fly(new FlightReading(timika.Latitude, timika.Longitude, 100, 0, 302, 302, 0, OnGround: true));
        test.Guide.CurrentGuideBook();

        Assert.Equal(31.6, test.Guide.CurrentMap().Recommendations.Single(sight => sight.Name == "Puncak Jaya").DistNm, 1);
    }

    [Fact]
    public void A_hidden_place_stays_hidden()
    {
        test.Settings.Current = test.Settings.Current with { HiddenPlaces = [new HiddenPlace("Kinderdijk"), new HiddenPlace("Rotterdam")] };

        var (guideBook, map) = FlyOverUtrecht(heading: 225);

        Assert.DoesNotContain("Kinderdijk", Names(map));
        Assert.DoesNotContain("Kinderdijk", Names(guideBook.Recommendations));
        Assert.DoesNotContain("Rotterdam", Names(guideBook.Cities));
    }

    [Fact]
    public void A_place_on_a_flight_list_is_left_out_also_under_the_name_of_its_article()
    {
        var ahead = EarthMath.Project(Utrecht, 90, 6);
        test.Places.Add(
            new Place("m", "Kasteel Vooruit", "historic castle", PlaceSource.Map, null, [ahead], HasWikipediaArticle: true, Wikidata: "Q1"),
            Article("a", "Forward Castle", ahead, 300_000) with { Wikidata = "Q1" });

        var (guideBook, map) = FlyOverUtrecht(heading: 90);

        Assert.Contains("Kasteel Vooruit", Names(guideBook.AheadCourse).Concat(Names(guideBook.AheadNow)));
        Assert.DoesNotContain("Forward Castle", Names(map));
    }

    [Fact]
    public void The_same_place_in_two_languages_counts_once()
    {
        test.Places.Add(Article("haag", "Den Haag", new LatLon(52.07, 4.30), 600_000, Town) with { Language = "nl", Wikidata = "Q36600" });
        test.Places.WikipediaPlaces[2] = test.Places.WikipediaPlaces[2] with { Wikidata = "Q36600" };

        var shown = Names(FlyOverUtrecht(heading: 90).Map);

        Assert.Contains("The Hague", shown);
        Assert.DoesNotContain("Den Haag", shown);
    }

    // ----- how they are picked
    [Fact]
    public void Places_close_to_a_pick_of_the_same_group_count_less()
    {
        var spot = EarthMath.Project(Utrecht, 0, 20);
        Place[] places =
        [
            Article("a", "Best", spot, 200_000), Article("b", "Next Door", EarthMath.Project(spot, 90, 2), 150_000),
            Article("c", "Far Away", EarthMath.Project(spot, 90, 4), 100_000), Article("d", "Town Next Door", EarthMath.Project(spot, 90, 1), 95_000, Town),
        ];

        // Next Door counts as 90,000: below Far Away (100,000) and Town Next Door, which is another group.
        Assert.Equal(["Best", "Far Away", "Town Next Door"], PickFrom(places, 3, Filters("national")).OnPage.Select(sight => sight.Name).Order());
    }

    [Fact]
    public void At_most_half_are_towns()
    {
        var places = Enumerable.Range(0, 6).Select(i => Article($"t{i}", $"Town {i}", EarthMath.Project(Utrecht, i * 60, 15), 500_000, Town))
            .Concat(Enumerable.Range(0, 6).Select(i => Article($"s{i}", $"Sight {i}", EarthMath.Project(Utrecht, i * 60, 25), 50_000)));

        var picked = PickFrom(places, 6, Filters("national")).OnPage;

        Assert.Equal((6, 3), (picked.Count, picked.Count(sight => sight.Name.StartsWith("Town"))));
    }

    [Fact]
    public void The_last_spot_is_for_atlas_obscura_when_it_is_no_town_passes_fame_and_is_not_next_to_a_pick()
    {
        Place Curious(string name, LatLon at, double score, string kind = PlaceKind.Sight) => Article(name, name, at, score, kind) with { AtlasObscuraSlug = "x" };
        var best = EarthMath.Project(Utrecht, 0, 20);
        Place[] places =
        [
            Article("a", "Best", best, 900_000), Article("b", "Second", EarthMath.Project(Utrecht, 90, 20), 800_000), Article("c", "Third", EarthMath.Project(Utrecht, 180, 20), 700_000),
            Curious("Too Little Known", EarthMath.Project(Utrecht, 200, 20), 6_000), Curious("A Town", EarthMath.Project(Utrecht, 220, 20), 60_000, Town),
            Curious("Next To Best", EarthMath.Project(best, 0, 0.5), 50_000),
        ];

        Assert.Equal(["Best", "Second", "Third"], PickFrom(places, 3, Filters("national")).OnPage.Select(sight => sight.Name).Order());

        var withCurious = places.Append(Curious("Curious Tower", EarthMath.Project(Utrecht, 270, 20), 40_000));
        Assert.Equal(["Best", "Curious Tower", "Second"], PickFrom(withCurious, 3, Filters("national")).OnPage.Select(sight => sight.Name).Order());
    }

    /// <summary>The Recommendations of 90 areas all over the world, worked out from the plan by another program.</summary>
    [Theory]
    [InlineData("famous", 1470, 1474)]
    [InlineData("national", 1758, 1763)]
    public void Ninety_areas_get_the_expected_recommendations(string step, int atLeast, int outOf)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(TestFiles.Fixture("fame", "recommendations.json")));
        var places = ReferencePlace.All.Select(place => new Place(
            place.Wikidata, place.Title, "Wikipedia landmark", PlaceSource.Wikipedia, "w_landmark", [place.Where], HasWikipediaArticle: true,
            Language: "en", Wikidata: place.Wikidata, AtlasObscuraSlug: place.OnAtlasObscura ? "x" : null, Kind: place.Kind, Score: place.Score,
            TourScore: place.TourScore, Tours: place.Tours, OrdinaryTown: place.OrdinaryTown, HasBroadType: true)).ToList();
        var same = 0;
        var total = 0;
        foreach (var area in file.RootElement.EnumerateObject().Select(area => area.Value))
        {
            var centre = new LatLon(area.GetProperty("centre")[0].GetDouble(), area.GetProperty("centre")[1].GetDouble());
            var expected = area.GetProperty(step).EnumerateArray().Select(name => name.GetString()!).ToHashSet();
            var near = places.Where(place => Math.Abs(place.Points[0].Latitude - centre.Latitude) < 1);
            same += PickFrom(near, 20, Filters(step), centre).OnPage.Count(sight => expected.Contains(sight.Name));
            total += expected.Count;
        }

        Assert.Equal(outOf, total);
        Assert.True(same >= atLeast, $"{same} of {total}");
    }

    [Theory]
    [InlineData("Tokyo", 35.4, 139.5)]
    [InlineData("Vienna", 48.0, 16.0)]
    [InlineData("Madrid", 40.2, -3.4)]
    public void World_cities_are_recommended(string city, double latitude, double longitude)
    {
        var from = new LatLon(latitude, longitude);
        var places = ReferencePlace.All.Where(place => EarthMath.DistanceNm(from, place.Where) < 45).Select(place => new Place(
            place.Wikidata, place.Title, "Wikipedia country", PlaceSource.Wikipedia, "w_city", [place.Where], HasWikipediaArticle: true,
            Wikidata: place.Wikidata, Kind: place.Kind, Score: place.Score, OrdinaryTown: place.OrdinaryTown));

        Assert.Contains(PickFrom(places, 20, Filters("famous"), from).OnPage, sight => sight.Name == city);
    }

    // ----- what the guide gets
    [Fact]
    public void Heading_east_the_guide_only_gets_what_is_off_the_nose()
    {
        SomethingAround();

        var (guideBook, map) = FlyOverUtrecht(heading: 90);

        Assert.Equal(["Het Loo Palace"], Names(guideBook.Recommendations));
        Assert.False(map.Recommendations.Single(sight => sight.Name == "Amsterdam").InGuideBook);
        Assert.True(map.Recommendations.Single(sight => sight.Name == "Het Loo Palace").InGuideBook);
    }

    [Fact]
    public void Heading_southwest_the_guide_gets_Kinderdijk_with_its_clock_position()
    {
        SomethingAround();

        var (guideBook, _) = FlyOverUtrecht(heading: 225);

        Assert.DoesNotContain("Amsterdam", Names(guideBook.Recommendations));    // behind you
        var kinderdijk = guideBook.Recommendations!.Single(place => place.Name == "Kinderdijk");
        Assert.Equal((12, 22.0, "235°T"), (kinderdijk.Clock, kinderdijk.DistNm, kinderdijk.HdgToFly));       // no variation from the sim in this test
    }

    [Fact]
    public void The_guide_gets_at_most_three_off_the_nose_and_five_when_there_is_little_else()
    {
        test.Places.Add([.. Enumerable.Range(0, 5).Select(i => Article($"n{i}", $"Ahead {i}", EarthMath.Project(Utrecht, 60 + (i * 14), 25), 200_000))]);

        Assert.Equal(5, FlyOverUtrecht(heading: 90).GuideBook.Recommendations!.Count);

        SomethingAround();
        Assert.Equal(3, FlyOverUtrecht(heading: 90).GuideBook.Recommendations!.Count);
    }

    // ----- the cities, for the guide only
    [Fact]
    public void The_guide_has_every_famous_ordinary_town_around_and_the_page_does_not()
    {
        var (guideBook, map) = FlyOverUtrecht(heading: 90);

        Assert.Equal(["Amsterdam", "Rotterdam", "Arnhem"], Names(guideBook.Cities));                             // closest first, not Baarn, and not The Hague: people visit it
        var rotterdam = guideBook.Cities![1];
        Assert.Equal((26.0, 5, "west-southwest"), (rotterdam.DistNm, rotterdam.Clock, rotterdam.Compass));
        Assert.Null(rotterdam.Type);
        Assert.DoesNotContain(map.Places, marker => marker.Name is "Rotterdam" or "Arnhem");
        Assert.DoesNotContain("Rotterdam", new[] { guideBook.AheadNow, guideBook.AheadCourse, guideBook.Around, guideBook.Passed }.SelectMany(Names));
    }

    [Fact]
    public void The_cities_are_there_whatever_you_chose_for_the_recommendations()
    {
        AtFame("everything");
        test.Settings.Current = test.Settings.Current with { RecommendationsNm = 5 };

        Assert.Equal(["Amsterdam", "Rotterdam", "Arnhem"], Names(FlyOverUtrecht(heading: 90).GuideBook.Cities));
    }

    [Fact]
    public void After_turning_away_from_the_course_there_is_nothing_ahead_on_it()
    {
        // Five minutes northwest towards a town on the course, then a turn to the east: the town is behind you now.
        var test = new TestGuide();
        test.Places.Add(TestGuide.MapPlace("t", "Course Castle", "historic castle", TestGuide.Point(18, 315)));
        var position = TestGuide.Start;
        for (var second = 0; second < 300; second++)
        {
            test.Guide.Update(TestGuide.Sample(position, track: 315));
            position = EarthMath.Project(position, 315, 120.0 / 3600);
            test.Clock.Advance(1);
        }

        test.LookAround();
        Assert.Equal(["Course Castle"], test.Names(test.Guide.CurrentGuideBook().AheadCourse));

        test.Guide.Update(TestGuide.Sample(position, track: 90));
        test.LookAround();

        Assert.Empty(test.Guide.CurrentGuideBook().AheadCourse!);
        Assert.Null(test.Guide.CurrentMap().Course);
    }

    // ----- Atlas Obscura
    [Fact]
    public void The_page_gets_the_atlas_obscura_link_and_the_guide_never_hears_of_atlas_obscura()
    {
        test.Places.Add(Article("curious", "Curious Tower", EarthMath.Project(Utrecht, 45, 25), 40_000) with { AtlasObscuraSlug = "curious-tower" });

        var (guideBook, map) = FlyOverUtrecht(heading: 90);

        Assert.Contains("Curious Tower", Names(guideBook.Recommendations));
        Assert.Contains("\"atlas_obscura_link\":\"https://www.atlasobscura.com/places/curious-tower\"", JsonSerializer.Serialize(map, PageJson.Options));
        Assert.DoesNotContain("atlas", PageJson.Of(guideBook)!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
    }
}
