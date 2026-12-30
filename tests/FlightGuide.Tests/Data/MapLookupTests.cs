using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.Guide;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Tests.Fakes;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Data;

/// <summary>The map lookups, against a small made-up map in a real database, with a plane at the start heading north.</summary>
public sealed class MapLookupTests : IDisposable
{
    private static readonly FlightReading InFlight = Sample(Start, track: 0.0, speedKnots: 100.0) with { HeightAboveGroundFeet = 1500 };
    private static readonly FlightReading OnRunway = InFlight with { HeightAboveGroundFeet = 0, SpeedKnots = 0, OnGround = true };

    private static readonly HashSet<string> NoArticles = [];

    private readonly TempData data = new();
    private readonly FakeSettings settings = new() { Filters = FilterTicks.Default() };

    public MapLookupTests()
    {
        data.MakeMap(
            ("osm:node:1", "On The Way", "place village", [Point(10, 0)], null),
            ("osm:node:2", "Far Off", "place village", [Point(10, 60)], null),
            ("osm:way:3", "Big River", "waterway river", [Point(6, 0), EarthMath.Project(Point(6, 0), 90, 3)], null),
            ("osm:node:4", "Home Field", "aeroway aerodrome", [Point(1, 180)], """{"icao": "KXYZ"}"""),
            ("osm:node:5", "High Peak", "natural peak", [Point(30, 10)], """{"ele": "3500", "wiki": 1}"""),
            ("osm:node:6", "Peak Behind", "natural peak", [Point(30, 180)], """{"ele": "3600"}"""),
            ("osm:node:7", "Low Hill", "natural peak", [Point(25, 0)], """{"ele": "1500"}"""));
    }

    private AreaLookup Search(IRegionStore? regions = null) =>
        new(data.Store, regions ?? new FakeRegionStore(), settings);

    public void Dispose() => data.Dispose();

    [Fact]
    public void Only_places_along_the_path()
    {
        var found = Search().FindOnMap(InFlight, course: 0, settings.Current, NoArticles);

        Assert.Equal(["Big River", "Home Field", "On The Way"], found.Places.Select(place => place.Name).Order());
        Assert.Equal(2, found.Places.Single(place => place.Name == "Big River").Points.Count);
    }

    [Fact]
    public void Airfield_code_and_article_flag()
    {
        var found = Search().FindOnMap(InFlight, course: 0, settings.Current, NoArticles);

        Assert.Equal("KXYZ", found.Places.Single(place => place.Name == "Home Field").Code);
        Assert.True(found.Peaks[0].HasWikipediaArticle);
    }

    [Fact]
    public void On_the_ground_all_around_you()
    {
        var found = Search().FindOnMap(OnRunway, course: 0, settings.Current, NoArticles);

        Assert.Equal(["Home Field"], found.Places.Select(place => place.Name));
    }

    [Fact]
    public void Peaks_ahead_and_high_enough()
    {
        var peaks = Search().FindOnMap(InFlight, course: 0, settings.Current, NoArticles).Peaks;

        Assert.Equal(["High Peak"], peaks.Select(peak => peak.Name));
        Assert.Equal(3500 * EarthMath.FeetPerMetre, peaks[0].ElevationFeet, precision: 6);
    }

    [Fact]
    public void Switching_a_filter_off_works_straight_away()
    {
        settings.Filters = FilterTicks.Default(("villages", false), ("peaks", false));

        var found = Search().FindOnMap(InFlight, course: 0, settings.Current, NoArticles);

        Assert.Equal(["Big River", "Home Field"], found.Places.Select(place => place.Name).Order());
        Assert.Empty(found.Peaks);
    }

    [Fact]
    public void Places_already_found_go_when_their_filter_is_switched_off()
    {
        var test = new TestGuide();
        var guide = new TourGuide(test.Clock, settings, settings, data.Store, test.Regions, TestGuide.Rules, TestGuide.Languages, test.Heard);
        guide.Update(InFlight);
        guide.RunLookup(LookupKind.Map);
        Assert.Contains("Big River", Mentioned(guide));

        settings.Filters = FilterTicks.Default(("rivers", false));
        guide.RunLookup(LookupKind.Map);

        var mentioned = Mentioned(guide);
        Assert.DoesNotContain("Big River", mentioned);
        Assert.Contains("Home Field", mentioned);
    }

    [Fact]
    public void A_scored_article_knows_its_outline_although_the_filter_is_not_ticked_and_keeps_its_own_name()
    {
        var guide = GuideOverAPark(score: 200_000, speaksUp: true);

        var place = Assert.Single(guide.NextStory()!.Places);

        Assert.Equal(("Long Canyon National Park", "Wikipedia landmark", 1.0), (place.Name, place.Type, place.DistNm));
        Assert.DoesNotContain("Long Canyon", Mentioned(guide));
        Assert.DoesNotContain(guide.CurrentMap().Places, marker => marker.Name == "Long Canyon");
    }

    [Theory]
    [InlineData(0, true)]                                       // no score
    [InlineData(200_000, false)]                                // the guide does not speak up by itself
    public void Without_a_score_or_without_speaking_up_the_outline_gives_no_story(int score, bool speaksUp)
    {
        var guide = GuideOverAPark(score, speaksUp);

        Assert.Null(guide.NextStory());
    }

    /// <summary>The park starts 1 nm ahead; its article is about a spot 15 nm further. Parks are not ticked.</summary>
    private TourGuide GuideOverAPark(int score, bool speaksUp)
    {
        data.MakeMap(("osm:relation:8", "Long Canyon", "boundary national park", [Point(1, 0), Point(16, 0)], null));
        data.TagWithWikidata("osm:relation:8", "Q8");
        data.MakeWikipedia((8, "Long Canyon National Park", Point(16, 0), "landmark", score));
        data.AddWikidataTypes((8, "Q8", []));
        settings.Filters = FilterTicks.Default(("parks", false));
        settings.Current = settings.Current with { SpeaksUp = speaksUp };
        var test = new TestGuide();
        var guide = new TourGuide(test.Clock, settings, settings, data.Store, test.Regions, TestGuide.Rules, TestGuide.Languages, test.Heard);
        guide.Update(InFlight);
        guide.RunLookup(LookupKind.Wikipedia);
        guide.RunLookup(LookupKind.Map);
        return guide;
    }

    [Fact]
    public void What_is_right_below_you()
    {
        data.DeleteMap();                                       // a fresh map with just these
        data.MakeMap(
            ("r1", "A12", "highway motorway", [EarthMath.Project(Start, 270, 0.1), EarthMath.Project(Start, 90, 0.1)], null),
            ("w1", "Kromme Rijn", "waterway river", [EarthMath.Project(Start, 0, 0.2), EarthMath.Project(Start, 0, 2)], null),
            ("a1", "Lunetten", "place suburb", [EarthMath.Project(Start, 180, 0.6)], null),
            ("far", "Far Road", "highway primary", [EarthMath.Project(Start, 90, 2)], null));

        var below = Search().FindOnMap(InFlight, 0, settings.Current, NoArticles).Below;

        Assert.Equal(new Dictionary<string, string> { ["road"] = "A12", ["water"] = "Kromme Rijn", ["area"] = "Lunetten" }, below.ToDictionary(entry => entry.Key, entry => entry.Value.Name));
    }

    [Fact]
    public void A_map_that_is_not_built_says_so()
    {
        data.DeleteMap();

        var problem = Assert.Throws<DataNotBuiltException>(() => Search().FindOnMap(InFlight, course: 0, settings.Current, NoArticles));

        Assert.Equal("not downloaded yet", problem.Message);
    }

    [Theory]
    [InlineData("3,012 m", 3012)]
    [InlineData("3012", 3012)]
    [InlineData("9880 ft", 3011.4)]
    [InlineData("1500;1600", 1500)]
    public void Elevation_is_read_in_metres_however_it_is_written(string text, double metres)
    {
        Assert.Equal(metres, AreaLookup.ParseElevationMetres(text)!.Value, tolerance: 0.1);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("")]
    [InlineData(null)]
    public void Elevation_that_is_no_number_is_unknown(string? text)
    {
        Assert.Null(AreaLookup.ParseElevationMetres(text));
    }

    private static IEnumerable<string> Mentioned(TourGuide guide)
    {
        var guideBook = guide.CurrentGuideBook();
        return new[] { guideBook.AheadNow, guideBook.AheadCourse, guideBook.Around, guideBook.Passed }.SelectMany(list => list ?? []).Select(place => place.Name);
    }
}
