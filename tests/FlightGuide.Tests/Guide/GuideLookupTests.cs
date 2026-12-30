using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Data;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>The course, the lookup schedule, failing lookups, the tour and where you are.</summary>
public class GuideLookupTests
{
    private static readonly Locality Gelderland = new("Netherlands", "Gelderland", "province");
    private static readonly Locality Utrecht = new("Netherlands", "Utrecht", "province");

    private readonly TestGuide test = new();

    private static readonly LookupKind[] AllLookups = [LookupKind.Map, LookupKind.Wikipedia, LookupKind.Borders];

    private void RunAllLookups()
    {
        foreach (var kind in AllLookups)
        {
            test.Guide.RunLookup(kind);
        }
    }

    private void FlyInCircles(int seconds)
    {
        var position = Start;
        for (var second = 0; second < seconds; second++)
        {
            var track = second * 6 % 360;
            test.Guide.Update(Sample(position, track, speedKnots: 90.0));
            position = EarthMath.Project(position, track, 90.0 / 3600);
            test.Clock.Advance(1);
        }
    }

    [Fact]
    public void Circling_is_maneuvering()
    {
        FlyInCircles(300);

        Assert.Equal("maneuvering", test.Guide.CurrentGuideBook().CourseName);
    }

    [Fact]
    public void The_tour_is_in_the_guide_book()
    {
        var catalog = FilterCatalogFile.Load();
        test.Guide.Update(Sample(Start, track: 0.0));

        test.Settings.Filters = catalog.Resolve(SavedFilterChoices.Nothing);
        Assert.Equal("Sightseeing: the best-known things to see", test.Guide.CurrentGuideBook().Tour);        // to start with

        test.Settings.Filters = catalog.Resolve(SavedFilterChoices.Nothing with { Tour = "history" });
        Assert.Equal("History: how old it is, who built it, who ruled, what people believed and what happened there", test.Guide.CurrentGuideBook().Tour);
    }

    public class Schedule
    {
        private readonly TestGuide test = new();

        public Schedule()
        {
            test.Guide.Update(Sample(Start, track: 0.0, speedKnots: 100.0));
            foreach (var kind in AllLookups)
            {
                test.Guide.RunLookup(kind);
            }
        }

        [Fact]
        public void All_lookups_run_every_second()
        {
            test.Clock.Advance(0.5);
            Assert.DoesNotContain(AllLookups, test.Guide.IsLookupDue);

            test.Clock.Advance(0.5);
            Assert.All(AllLookups, kind => Assert.True(test.Guide.IsLookupDue(kind)));
        }

        [Fact]
        public void How_often_is_set_per_lookup()
        {
            test.Settings.Current = new GuideSettings { LookupEverySeconds = new LookupSeconds(Map: 1, Wikipedia: 10, Borders: 60) };

            test.Clock.Advance(5);

            Assert.Equal([true, false, false], AllLookups.Select(test.Guide.IsLookupDue));
        }

        [Fact]
        public void No_lookups_without_the_sim()
        {
            test.Clock.Advance(5);
            test.Guide.SimNotRunning("sim not running");

            Assert.False(test.Guide.IsLookupDue(LookupKind.Map));
        }

        [Fact]
        public void Lookups_run_on_the_ground_too()
        {
            test.Clock.Advance(5);
            test.Guide.Update(Sample(Start, track: 0.0, speedKnots: 0.0) with { OnGround = true });

            Assert.True(test.Guide.IsLookupDue(LookupKind.Map));
            Assert.True(test.Guide.IsLookupDue(LookupKind.Wikipedia));
        }

        [Fact]
        public void Each_lookup_asks_only_its_own_data()
        {
            var fresh = new TestGuide();
            fresh.Guide.Update(Sample(Start, track: 0.0));

            fresh.Guide.RunLookup(LookupKind.Map);
            Assert.Equal((1, 0, 0), (fresh.Places.MapAsked > 0 ? 1 : 0, fresh.Places.WikipediaAsked, fresh.Regions.Asked));

            fresh.Guide.RunLookup(LookupKind.Wikipedia);
            Assert.Equal((1, 1, 0), (fresh.Places.MapAsked > 0 ? 1 : 0, fresh.Places.WikipediaAsked, fresh.Regions.Asked));

            fresh.Guide.RunLookup(LookupKind.Borders);
            Assert.Equal((1, 1, 1), (fresh.Places.MapAsked > 0 ? 1 : 0, fresh.Places.WikipediaAsked, fresh.Regions.Asked));
        }
    }

    [Fact]
    public void A_big_outline_stays_while_a_part_of_it_is_near_however_far_away_its_first_corner_is()
    {
        test.Places.Add(MapPlace("park", "Long Canyon", "boundary national park", Point(200, 0), Point(1, 0)));

        test.Fly(Sample(Start, track: 0.0));

        Assert.Equal(["Long Canyon"], test.Names(test.Guide.CurrentGuideBook().AheadNow));
    }

    [Fact]
    public void A_big_outline_goes_when_all_of_it_is_far_away()
    {
        test.Places.Add(MapPlace("park", "Long Canyon", "boundary national park", Point(5, 0), Point(1, 0)));
        test.Fly(Sample(Start, track: 0.0));

        test.Places.MapPlaces.Clear();
        for (var flownNm = 5; flownNm <= 100; flownNm += 5)
        {
            test.Fly(Sample(Point(flownNm, 0), track: 0.0));
        }

        Assert.Empty(test.Guide.LocalNames());
    }

    [Fact]
    public void A_failing_database_is_reported_in_the_guide_book()
    {
        test.Guide.Update(Sample(Start, track: 0.0, speedKnots: 100.0));

        test.Places.MapFailure = new IOException("down");
        RunAllLookups();
        Assert.Equal("Map: down", test.Guide.CurrentGuideBook().LookupProblem);

        test.Places.WikipediaFailure = new IOException("down");
        test.Regions.Failure = new IOException("down");
        test.Places.MapFailure = null;
        RunAllLookups();
        Assert.Equal("Wikipedia: down; Borders: down", test.Guide.CurrentGuideBook().LookupProblem);

        test.Places.WikipediaFailure = null;
        test.Regions.Failure = null;
        RunAllLookups();
        Assert.Null(test.Guide.CurrentGuideBook().LookupProblem);
    }

    [Fact]
    public void Data_that_is_not_built_yet_says_so()
    {
        test.Guide.Update(Sample(Start, track: 0.0));
        test.Places.MapFailure = new DataNotBuiltException("not downloaded yet");

        RunAllLookups();

        Assert.Equal("Map: not downloaded yet", test.Guide.CurrentGuideBook().LookupProblem);
    }

    public class WhereAreYou
    {
        private readonly TestGuide test = new();

        public WhereAreYou()
        {
            test.Guide.Update(Sample(Start, track: 0.0, speedKnots: 100.0));
        }

        private void LookUp(Locality answer)
        {
            test.Regions.Answer = answer;
            test.Guide.RunLookup(LookupKind.Borders);
        }

        [Fact]
        public void Country_and_region()
        {
            LookUp(Gelderland);

            var guideBook = test.Guide.CurrentGuideBook();

            Assert.Equal(("Netherlands", "Gelderland (province)"), (guideBook.Country, guideBook.Region));
            Assert.Null(guideBook.CrossedInto);
        }

        [Fact]
        public void Over_the_sea()
        {
            LookUp(Locality.OverTheSea);

            var guideBook = test.Guide.CurrentGuideBook();

            Assert.Equal("over the sea", guideBook.Country);
            Assert.Null(guideBook.Region);
        }

        [Fact]
        public void Crossing_into_another_region_shows_for_a_while()
        {
            LookUp(Gelderland);
            test.Clock.Advance(60);
            LookUp(Utrecht);
            test.Clock.Advance(60);

            Assert.Equal("Utrecht (province), 1 min ago", test.Guide.CurrentGuideBook().CrossedInto);

            test.Clock.Advance(new GuideSettings().CrossedShowSeconds);
            Assert.Null(test.Guide.CurrentGuideBook().CrossedInto);
        }

        [Fact]
        public void A_new_flight_is_not_a_crossing()
        {
            LookUp(Gelderland);
            test.Guide.Update(Sample(new LatLon(Start.Latitude + 1, Start.Longitude), track: 0.0, speedKnots: 100.0));     // teleport

            LookUp(Utrecht);

            Assert.Null(test.Guide.CurrentGuideBook().CrossedInto);
        }

        [Fact]
        public void What_was_found_for_the_flight_before_a_teleport_is_not_used()
        {
            test.Regions.WhileSearching = () =>
                test.Guide.Update(Sample(new LatLon(Start.Latitude + 1, Start.Longitude), track: 0.0, speedKnots: 100.0));

            LookUp(Gelderland);

            Assert.Null(test.Guide.CurrentGuideBook().Region);
            Assert.True(test.Guide.IsLookupDue(LookupKind.Borders));
        }

        [Fact]
        public void On_the_ground_the_lists_look_all_around_and_the_airport_shows()
        {
            test.Clock.Advance(new GuideSettings().HistoryStepSeconds);
            test.Guide.Update(Sample(Start, track: 123.0, speedKnots: 0.0) with { OnGround = true });
            test.Places.Add(
                MapPlace("f", "Big Field", "aeroway aerodrome", Point(0.4, 90)) with { Code = "KXYZ" },
                MapPlace("v", "Far Castle", "historic castle", Point(4.0, 180)));
            test.LookAround();

            var guideBook = test.Guide.CurrentGuideBook();

            Assert.True(guideBook.OnGround);
            Assert.Equal("on the ground", guideBook.CourseName);
            Assert.Equal(new NearestPlace("Big Field", "aerodrome", 0.4, EarthMath.ClockPosition(90 - 123), Sides.Of(90 - 123), "KXYZ"), guideBook.Airport);
            Assert.Equal(["Big Field", "Far Castle"], test.Names(guideBook.Around));         // 4 nm counts on the ground
        }

        [Fact]
        public void No_airport_when_far_away()
        {
            test.Places.Add(MapPlace("f", "Big Field", "aeroway aerodrome", Point(new GuideSettings().AirportNm + 1, 90)));
            test.LookAround();

            Assert.Null(test.Guide.CurrentGuideBook().Airport);
        }

        [Fact]
        public void The_nearest_town_and_airport_show_on_a_tour_without_them()
        {
            test.Settings.Filters = TempData.Catalog.Resolve(new SavedFilterChoices("military", "national", SavedFilterChoices.Nothing.MyTours));
            test.Places.Add(
                MapPlace("f", "Big Field", "aeroway aerodrome", Point(0.4, 90)) with { Filter = "airports" },
                MapPlace("a", "Bigtown", "place town", Point(3.0, 90)) with { Filter = "towns" });
            test.LookAround();

            var guideBook = test.Guide.CurrentGuideBook();
            Assert.Equal(("Big Field", "Bigtown"), (guideBook.Airport?.Name, guideBook.NearestTown?.Name));
        }

        [Fact]
        public void The_nearest_town_ignores_other_places()
        {
            test.Places.Add(
                MapPlace("a", "Bigtown", "place town", Point(3.0, 90)),
                MapPlace("b", "Smallville", "place village", Point(1.5, 270)),
                MapPlace("c", "Lone Peak", "natural peak", Point(0.5, 0)));
            test.LookAround();

            Assert.Equal(new NearestPlace("Smallville", "village", 1.5, 9, "left", null), test.Guide.CurrentGuideBook().NearestTown);
        }
    }

    [Fact]
    public void A_guide_book_without_a_flight_only_says_why()
    {
        var guideBook = test.Guide.CurrentGuideBook();

        Assert.Equal("starting", guideBook.Status);
        Assert.Null(guideBook.Lat);
        Assert.False(guideBook.IsOk());
    }
}
