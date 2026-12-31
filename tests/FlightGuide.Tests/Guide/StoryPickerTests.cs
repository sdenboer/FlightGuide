using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.Guide;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>Which place the guide speaks up about, and when: fixed rules, so the same flight always gives the same places.</summary>
public class StoryPickerTests
{
    private readonly TestGuide test = new();

    public StoryPickerTests() => Choose("sightseeing", "national");

    private void Choose(string tour, string fame) =>
        test.Settings.Filters = TempData.Catalog.Resolve(new SavedFilterChoices(tour, fame, SavedFilterChoices.Nothing.MyTours));

    private static Place Article(string name, double score, LatLon at) => WikipediaPlace(name, name, "Wikipedia landmark", at, score, broad: true);

    /// <summary>Flying north from the start; what the guide should tell about now.</summary>
    private Story? Next(double speedKnots = 110, bool onGround = false, double track = 0, double heightFeet = 1000)
    {
        test.Fly(Sample(Start, track, speedKnots) with { OnGround = onGround, HeightAboveGroundFeet = heightFeet });
        return test.Guide.NextStory();
    }

    private static string? Name(Story? story) => story is null ? null : string.Join(" + ", story.Places.Select(place => place.Name));

    /// <summary>The guide tells it, as VoiceChat does.</summary>
    private void Tell(Story story)
    {
        test.Guide.MarkTold(story);
        test.Guide.GuideIsTalking(story);
    }

    [Fact]
    public void Quiet_on_the_ground_and_without_the_sim()
    {
        test.Places.Add(Article("Big Castle", 50_000, Point(1, 0)));
        Assert.Null(Next(onGround: true));
        Assert.Equal("Big Castle", Name(Next()));

        test.Guide.SimNotRunning("sim not running");
        Assert.Null(test.Guide.NextStory());
    }

    [Theory]
    [InlineData(0, 2, "Ahead, about 2 miles away: Big Castle.")]
    [InlineData(45, 2, "Ahead on your right, about 2 miles away: Big Castle.")]
    [InlineData(-45, 1, "Ahead on your left, about a mile away: Big Castle.")]
    [InlineData(90, 0.4, "On your right, less than a mile away: Big Castle.")]
    [InlineData(-90, 2, "On your left, about 2 miles away: Big Castle.")]
    public void The_opening_says_where_the_place_is_now(double degrees, double distanceNm, string opening)
    {
        test.Places.Add(Article("Big Castle (Utah)", 50_000, Point(1, 0)));
        var story = Next()!;

        test.Fly(Sample(SeenFrom(degrees, distanceNm), 0, 110) with { HeightAboveGroundFeet = 1000 });

        Assert.Equal(opening, test.Guide.OpeningNow(story));

        static LatLon SeenFrom(double degrees, double distanceNm)
        {
            var (latitude, longitude) = EarthMath.Project(Point(1, 0), degrees + 180, distanceNm);
            return new LatLon(latitude, longitude);
        }
    }

    [Fact]
    public void The_card_goes_by_the_nearest_point_of_the_outline_like_the_opening()
    {
        test.Places.Add(Article("Long Lake", 50_000, Point(6, 0)) with { Points = [Point(1, 0), Point(6, 0), Point(6, 10)] });
        var story = Next()!;

        var now = test.Guide.WhereNow(story)!;

        Assert.Equal(("Long Lake", 1.0, "ahead"), (now.Name, now.DistNm, now.Side));
        test.Guide.SimNotRunning("sim not running");
        Assert.Null(test.Guide.WhereNow(story));
    }

    [Fact]
    public void The_opening_goes_by_the_nearest_point_of_the_outline_and_there_is_none_for_a_place_you_passed()
    {
        test.Places.Add(Article("Long Lake", 50_000, Point(6, 0)) with { Points = [Point(1, 0), Point(6, 0), Point(6, 10)] });
        var story = Next()!;

        Assert.Equal("Ahead, about a mile away: Long Lake.", test.Guide.OpeningNow(story));

        test.Fly(Sample(Point(8, 0), 0, 110) with { HeightAboveGroundFeet = 1000 });
        Assert.Null(test.Guide.OpeningNow(story));
    }

    [Fact]
    public void A_sight_you_ask_for_does_not_wait_and_a_story_is_never_a_sight()
    {
        test.Settings.Current = test.Settings.Current with { SpeaksUp = false, Stories = false };
        test.Places.Add(Article("Big Castle", 50_000, Point(1, 0)));
        Assert.Null(Next());
        test.Guide.GuideIsTalking(null);                           // the pauses start

        Assert.Equal(["Big Castle", "Big Castle", null], CommentaryType.All.Select(type => Name(test.Guide.NextStory(type))));
        Assert.Null(test.Guide.NextStory());
    }

    [Theory]
    [InlineData("", "api", false)]
    [InlineData("F8", "api", true)]
    [InlineData("F8", "desktop", false)]
    public void Stories_are_looked_up_when_a_key_can_ask_for_them(string key, string mode, bool isNeeded)
    {
        var settings = new GuideSettings { GuideMode = mode, Stories = false }.WithKeyOf(CommentaryType.All[2], key);

        Assert.Equal(isNeeded, settings.NeedsStories());
    }

    [Fact]
    public void The_log_tells_why_it_is_quiet_and_only_when_that_changes()
    {
        var logLines = new ListLogWriter();
        var guide = new TourGuide(
            test.Clock, test.Settings, test.Settings, test.Places, test.Regions, Rules, TestGuide.Languages, test.Heard, new ActivityLog(test.Clock, logLines));
        foreach (var onGround in new[] { true, true, false, false })
        {
            guide.Update(Sample(Start, 0) with { OnGround = onGround });
            guide.NextStory();
        }

        Assert.Equal(
            ["speaking up: silent, on the ground", "speaking up: silent, no new place in reach"],
            logLines.Details.Select(line => line[(line.IndexOf(']') + 1)..].Trim()));
    }

    [Fact]
    public void Above_a_big_city_the_outlines_are_not_gone_through_again_for_every_article()
    {
        const long tenMegabytes = 10_000_000;
        var articles = Enumerable.Range(0, 300).Select(i => Article($"Castle {i}", 5, Point(30, i))).ToList();
        var outlines = Enumerable.Range(0, 5000).Select(i => MapPlace($"way/{i}", $"Building {i}", "building", Point(20, i))).ToList();
        var fame = new FameFilter(test.Settings.Filters, Rules);
        var told = new ToldPlaces();
        var picker = new StoryPicker(told, new AreaStories(told, new HeardStories(test.Heard)));
        var around = new Surroundings();
        around.Remember(articles);
        around.Remember(new MapFindings([], outlines, [], [], [], new Dictionary<string, Place>()));
        Look();                                                // the first time also loads the code

        var before = GC.GetAllocatedBytesForCurrentThread();
        Look();

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, tenMegabytes);

        void Look() => picker.Pick(Sample(Start, 0), around, fame, test.Settings.Current, nowSeconds: 1000);
    }

    [Theory]
    [InlineData(99, true)]
    [InlineData(-99, true)]
    [InlineData(101, false)]
    [InlineData(180, false)]
    public void Only_what_is_not_behind_you_by_the_track(double bearing, bool told)
    {
        test.Places.Add(Article("Big Castle", 50_000, Point(1, bearing + 40)));

        Assert.Equal(told, Next(speedKnots: 0, track: 40) is not null);
    }

    [Theory]
    [InlineData(40, true)]
    [InlineData(-40, true)]
    [InlineData(46, false)]                                    // 1 nm away: behind you after 28 seconds at 110 knots
    public void Only_what_is_not_behind_you_when_the_story_ends(double bearing, bool told)
    {
        test.Places.Add(Article("Big Castle", 50_000, Point(1, bearing)));

        Assert.Equal(told, Next() is not null);
    }

    [Theory]
    [InlineData(StoryDistance.Normal, 60, 800, 1.5)]           // 90 seconds is 1.5 nm
    [InlineData(StoryDistance.Normal, 110, 2500, 2.75)]
    [InlineData(StoryDistance.Normal, 70, 10_000, 6.58)]       // slow but high: 4 times the height
    [InlineData(StoryDistance.Normal, 420, 1500, 6.17)]        // fast but low: at most 25 times the height
    [InlineData(StoryDistance.Normal, 450, 35_000, 15)]        // never farther than this
    [InlineData(StoryDistance.Close, 60, 800, 1)]
    [InlineData(StoryDistance.Close, 70, 10_000, 4.94)]
    [InlineData(StoryDistance.Far, 60, 800, 2.25)]
    [InlineData(StoryDistance.Far, 70, 10_000, 8.23)]
    public void It_reaches_farther_when_you_fly_faster_or_higher(StoryDistance distance, double speedKnots, double heightFeet, double reachNm)
    {
        test.Settings.Current = test.Settings.Current with { AroundNm = 1, StoryDistance = distance };           // whatever "around you" is
        test.Places.Add(Article("Too Far", 90_000, Point(reachNm + 0.05, 60)));
        Assert.Null(Next(speedKnots, heightFeet: heightFeet));

        test.Places.Add(Article("Near Enough", 50_000, Point(reachNm - 0.05, 60)));
        Assert.Equal("Near Enough", Name(Next(speedKnots, heightFeet: heightFeet)));
    }

    [Theory]
    [InlineData(0, 5.7, false)]                                // 10,000 ft is 1.65 nm: 3.5 times that is hidden by the nose
    [InlineData(0, 5.8, true)]
    [InlineData(80, 2.4, false)]                               // and 1.5 times beside you
    [InlineData(80, 2.6, true)]
    public void Not_what_is_hidden_under_the_plane(double bearing, double distanceNm, bool told)
    {
        test.Places.Add(Article("Big Castle", 50_000, Point(distanceNm, bearing)));

        Assert.Equal(told, Next(speedKnots: 70, heightFeet: 10_000) is not null);
    }

    [Fact]
    public void The_distance_goes_to_the_nearest_point_of_the_outline_on_the_map()
    {
        var middle = Point(6, 0);
        test.Places.Add(
            Article("Long Lake", 50_000, middle) with { Wikidata = "Q1" },
            new Place("lake", "The Long Lake", "natural water", PlaceSource.Map, "lakes", [Point(1, 0), Point(11, 0)], HasWikipediaArticle: true, Wikidata: "Q1"));

        var story = Next()!;

        Assert.Equal(("The Long Lake", "natural water", 1.0, 12), (story.Places[0].Name, story.Places[0].Type, story.Places[0].DistNm, story.Places[0].Clock));
    }

    [Fact]
    public void The_guide_gets_what_there_is_to_know_about_the_place()
    {
        test.Places.Add(Article("Big Castle", 50_000, Point(1, 90)) with { Description = "castle in Utah", Year = 1701 });

        var place = Next(speedKnots: 0)!.Places[0];

        Assert.Equal(("castle in Utah", 1701, "national", 3, 1.0), (place.About, place.Year, place.Fame, place.Clock, place.DistNm));
    }

    [Fact]
    public void The_highest_score_wins_and_on_a_tie_the_name()
    {
        test.Places.Add(Article("B", 50_000, Point(1, 10)), Article("A", 50_000, Point(1.2, 10)), Article("C", 40_000, Point(0.9, 0)));

        var told = new List<string?>();
        for (var i = 0; i < 4; i++)
        {
            var story = Next();
            told.Add(Name(story));
            if (story is not null)
            {
                Tell(story);
            }

            test.Clock.Advance(120);
        }

        Assert.Equal(["A", "B", "C", null], told);                  // and none of them twice
    }

    [Theory]
    [InlineData(100_000, "Best + Second")]
    [InlineData(99_999, "Best")]
    public void Two_famous_places_are_told_in_one_go(double second, string expected)
    {
        test.Places.Add(Article("Best", 300_000, Point(1, 0)), Article("Second", second, Point(1, 20)), Article("Third", 40_000, Point(1, 40)));

        Assert.Equal(expected, Name(Next()));
    }

    [Fact]
    public void The_pause_starts_at_the_last_story_and_at_the_last_answer()
    {
        test.Places.Add(Article("One", 60_000, Point(1, 0)), Article("Two", 50_000, Point(1, 0)), Article("Three", 40_000, Point(1, 0)));
        Tell(Next()!);

        test.Clock.Advance(119);
        Assert.Null(Next());
        test.Clock.Advance(1);
        Assert.Equal("Two", Name(Next()));

        test.Guide.GuideIsTalking(null);                            // an answer to the pilot
        test.Clock.Advance(119);
        Assert.Null(Next());
        test.Clock.Advance(1);
        Assert.Equal("Two", Name(Next()));
    }

    [Theory]
    [InlineData(120_000, "Wonder")]                            // twice as good, and past before the pause after the park is over
    [InlineData(110_000, "Park")]
    public void It_waits_for_a_much_better_place_that_it_would_miss(double score, string firstStory)
    {
        test.Places.Add(Article("Park", 60_000, Point(2, 20)), Article("Wonder", score, Point(4, 0)));

        Assert.Equal(firstStory, FirstStory());
    }

    [Fact]
    public void It_does_not_wait_for_what_can_still_be_told_after_the_pause()
    {
        test.Places.Add(Article("Park", 60_000, Point(2, 20)), Article("Wonder", 900_000, Point(6, 0)));

        Assert.Equal("Park", FirstStory());
    }

    private string? FirstStory() => Enumerable.Range(0, 120)
        .Select(second => Name(NextAt(second)))
        .FirstOrDefault(name => name is not null);

    /// <summary>What the guide tells about after flying north for so long at 110 knots.</summary>
    private Story? NextAt(int second)
    {
        test.Fly(Sample(Point(second * 110.0 / 3600, 0), 0, 110));
        return test.Guide.NextStory();
    }

    [Fact]
    public void Ordinary_towns_count_and_hidden_places_and_banks_do_not()
    {
        test.Settings.Current = test.Settings.Current with { HiddenPlaces = [new HiddenPlace("Hidden Castle")] };
        test.Places.Add(
            Article("Hidden Castle", 90_000, Point(1, 0)),
            Article("Some Bank", 0, Point(1, 0)) with { Kind = PlaceKind.No },
            Article("Arnhem", 60_000, Point(1, 0)) with { Kind = PlaceKind.Town, OrdinaryTown = true });

        Assert.Equal("Arnhem", Name(Next()));
        Choose("sightseeing", "everything");
        Tell(Next()!);
        test.Clock.Advance(1000);
        Assert.Null(Next());
    }

    [Fact]
    public void What_fits_the_tour_needs_one_step_less()
    {
        test.Places.Add(Article("Old Fort", 6_000, Point(1, 0)) with { TourScore = 6_000, Tours = ["military"] });
        Assert.Null(Next());

        Choose("military", "national");
        var story = Next()!;

        Assert.False(story.IsFiller);
        Assert.True(story.Places[0].FitsTour);
    }

    [Fact]
    public void After_five_quiet_minutes_the_best_place_one_step_lower()
    {
        test.Places.Add(Article("Local Mill", 9_000, Point(1, 0)), Article("Local Church", 8_000, Point(1, 0)), Article("Nobody Knows", 4_000, Point(1, 0)));
        Assert.Null(Next());
        test.Clock.Advance(299);
        Assert.Null(Next());

        test.Clock.Advance(1);
        var filler = Next()!;
        Assert.Equal(("Local Mill", true), (Name(filler), filler.IsFiller));

        Tell(filler);
        test.Clock.Advance(299);
        Assert.Null(Next());
        test.Clock.Advance(1);
        Assert.Equal("Local Church", Name(Next()));

        test.Guide.GuideIsTalking(null);
        test.Clock.Advance(299);
        Assert.Null(Next());
        test.Clock.Advance(1);
        Tell(Next()!);
        test.Clock.Advance(1000);
        Assert.Null(Next());                                        // 4,000 is two steps lower
    }

    [Fact]
    public void With_a_pause_of_ten_minutes_a_lesser_known_place_waits_ten_minutes_too()
    {
        test.Settings.Current = test.Settings.Current with { SpeaksUpSeconds = 10 * 60 };
        test.Places.Add(Article("Local Mill", 9_000, Point(1, 0)), Article("Local Church", 8_000, Point(1, 0)));
        Assert.Null(Next());
        test.Clock.Advance(599);
        Assert.Null(Next());

        test.Clock.Advance(1);
        Tell(Next()!);
        test.Clock.Advance(599);
        Assert.Null(Next());

        test.Clock.Advance(1);
        Assert.Equal("Local Church", Name(Next()));
    }

    [Fact]
    public void A_filler_does_not_hold_up_a_good_place()
    {
        test.Places.Add(Article("Local Mill", 9_000, Point(1, 0)));
        Next();
        test.Clock.Advance(300);
        Tell(Next()!);

        test.Places.Add(Article("Big Castle", 50_000, Point(1, 0)));
        test.Clock.Advance(1);

        Assert.Equal("Big Castle", Name(Next()));
    }

    [Fact]
    public void At_everything_there_is_nothing_lower_to_fill_with()
    {
        Choose("sightseeing", "everything");
        test.Places.Add(Article("Tiny Mill", 10, Point(1, 0)));

        Assert.False(Next()!.IsFiller);
    }

    [Fact]
    public void A_place_that_the_guide_named_in_an_answer_is_told_too()
    {
        test.Places.Add(Article("Big Castle", 50_000, Point(1, 0)) with { Wikidata = "Q1" }, Article("Best", 40_000, Point(1.2, 0)), Article("Old Tower (Utah)", 35_000, Point(1.4, 0)));
        test.Fly(Sample(Start, 0, 110));

        test.Guide.MarkNamed(test.Guide.CurrentGuideBook(), "That's the big castle, the best view around, next to the Old Tower.");

        Assert.Equal("Best", Name(test.Guide.NextStory()));
    }

    [Fact]
    public void A_new_flight_starts_with_an_empty_list()
    {
        test.Places.Add(Article("Big Castle", 50_000, Point(1, 0)));
        Tell(Next()!);
        test.Clock.Advance(1000);
        Assert.Null(Next());

        test.Guide.Update(Sample(Point(50, 0), 0));                 // a teleport away, and one back
        Assert.Equal("Big Castle", Name(Next()));
    }

    [Fact]
    public void The_same_flight_twice_gives_the_same_places_at_the_same_seconds_and_none_twice()
    {
        var first = FlyPast();

        Assert.True(first.Count > 5);
        Assert.Equal(first, FlyPast());
        Assert.Equal(first.Count, first.Select(story => story.Name).Distinct().Count());
    }

    /// <summary>Twenty minutes north past forty places of all scores, telling each story in 15 seconds.</summary>
    private static List<(int Second, string? Name)> FlyPast()
    {
        var test = new TestGuide();
        test.Settings.Filters = TempData.Catalog.Resolve(SavedFilterChoices.Nothing);
        test.Places.Add([.. Enumerable.Range(0, 40).Select(i => Article($"Place {i}", 3_000 * ((i * 7 % 40) + 1), EarthMath.Project(Point(i, 0), 90, (i % 5) - 2)))]);
        var told = new List<(int, string?)>();
        for (var second = 0; second < 1200; second++)
        {
            test.Fly(Sample(Point(second * 110.0 / 3600, 0), 0, 110));
            if (test.Guide.NextStory() is { } story)
            {
                told.Add((second, Name(story)));
                test.Guide.MarkTold(story);
                test.Guide.GuideIsTalking(story);
            }

            test.Clock.Advance(1);
        }

        return told;
    }
}
