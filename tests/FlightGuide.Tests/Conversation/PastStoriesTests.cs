using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Guide;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Conversation;

/// <summary>After a long silence the guide tells what once happened in this part of the world, when there is an article about it.</summary>
public class PastStoriesTests
{
    private const double LongSilenceSeconds = 10 * 60;
    private const double SouthOfUs = 180;


    private readonly TestGuide test = new();

    public PastStoriesTests()
    {
        test.Settings.Filters = TempData.Catalog.Resolve(new SavedFilterChoices("sightseeing", "national", SavedFilterChoices.Nothing.MyTours));
        test.Settings.Current = test.Settings.Current with { Stories = true };
        test.Regions.Answer = new Locality("United States of America", "Utah", "state");
        test.Places.Add(WikipediaPlace("Utah", "Utah", "Wikipedia adm1st", Start, kind: PlaceKind.Area));
        test.Articles.Sections["Utah"] = [Chapter("History")];
    }

    private static ArticleSection Chapter(string title) => new(title, 2, new string('x', 600));

    private static PastArticle Past(string title, double distanceNm, string kind = PastArticle.Event, long views = 10_000) =>
        new(WikipediaPlace(title, title, "Wikipedia article", Point(distanceNm, SouthOfUs)), kind, views);

    private void AddPast(string title, double distanceNm = 40, string kind = PastArticle.Event, long views = 10_000, int characters = 3000)
    {
        test.Places.PastArticles.Add(Past(title, distanceNm, kind, views));
        test.Articles.Sections[title] = [new ArticleSection("", 1, new string('x', characters))];
    }

    private Story? After(double seconds)
    {
        test.Clock.Advance(seconds);
        test.Guide.Update(Sample(Start, 0));
        test.Guide.RunLookup(LookupKind.Borders);
        test.LookAround();
        return test.Guide.NextStory();
    }

    private string TellAfter(double seconds) => Told(After(seconds)!).Places.Single().Name;

    private string? OpeningAfter(double seconds) => Told(After(seconds)!).Opening;

    private Story Told(Story story)
    {
        test.Guide.MarkTold(story);
        test.Guide.GuideIsTalking(story);
        return story;
    }

    [Fact]
    public void What_happened_here_comes_before_the_region_and_opens_with_how_far_away_it_was()
    {
        AddPast("Mountain fire", distanceNm: 94);
        After(0);

        var story = After(LongSilenceSeconds)!;

        Assert.Equal("Mountain fire", story.Places.Single().Name);
        Assert.Equal("About 95 miles away to the south: Mountain fire.", story.Opening);
        Assert.Equal(3000, story.Chapter!.Text.Length);
    }

    [Fact]
    public void The_openings_take_turns_and_a_story_about_the_region_does_not_count()
    {
        AddPast("Mountain fire", distanceNm: 40);
        AddPast("Ghost town", distanceNm: 40, PastArticle.PlaceWithAPast);
        After(0);

        Assert.Equal("About 40 miles away to the south: Mountain fire.", OpeningAfter(LongSilenceSeconds));
        Assert.Equal("Ghost town, about 40 miles away to the south.", OpeningAfter(LongSilenceSeconds));
        Assert.Equal("Below us: Utah.", OpeningAfter(LongSilenceSeconds));

        AddPast("Flood", distanceNm: 40);
        Assert.Equal("To the south, about 40 miles away: Flood.", OpeningAfter(LongSilenceSeconds));
    }

    [Fact]
    public void The_openings_about_regions_take_turns_and_a_region_you_heard_about_gets_its_own()
    {
        test.Places.Add(WikipediaPlace("Colorado Plateau", "Colorado Plateau", "Wikipedia adm1st", Start, kind: PlaceKind.Area));
        test.Regions.Answer = new Locality("Utah", "Colorado Plateau", "state");
        test.Articles.Sections["Colorado Plateau"] = [Chapter("History"), Chapter("Wildlife")];
        After(0);

        Assert.Equal("Below us: Colorado Plateau.", OpeningAfter(LongSilenceSeconds));
        Assert.Equal("More about this area: Colorado Plateau.", OpeningAfter(LongSilenceSeconds));
        Assert.Equal("Where we are now: Utah.", OpeningAfter(LongSilenceSeconds));
    }

    [Fact]
    public void A_flight_begins_with_another_opening_after_the_stories_you_heard()
    {
        test.Heard.Saved = [new HeardStory(new ArticleTitle("en", "Mountain fire"), PastArticle.Event)];
        test.StartTheApp();
        After(0);

        Assert.Equal("All around us: Utah.", OpeningAfter(LongSilenceSeconds));
    }

    [Fact]
    public void The_nearest_ring_first_then_by_kind_and_then_what_is_read_most()
    {
        PastArticle[] articles =
        [
            Past("Too far", 110), Past("Ghost town", 20, PastArticle.PlaceWithAPast, 90_000), Past("Battle", 20, PastArticle.Battle, 90_000),
            Past("Less read", 10), Past("Third ring", 60, views: 90_000), Past("Second ring", 50, views: 90_000), Past("Much read", 26, views: 20_000),
        ];

        Assert.Equal(["Much read", "Less read", "Battle", "Ghost town", "Second ring", "Third ring"], PastArticle.BestFirst(Start, articles).Select(entry => entry.Article.Name));
    }

    [Fact]
    public void Above_Arnhem_its_own_battle_comes_before_a_disaster_in_Leiden()
    {
        PastArticle[] articles = [Past("Leiden gunpowder disaster", 50, views: 10_544), Past("Battle of Arnhem", 5, PastArticle.Battle, views: 207_001)];

        Assert.Equal("Battle of Arnhem", PastArticle.BestFirst(Start, articles)[0].Article.Name);
    }

    [Fact]
    public void Never_two_of_the_same_kind_in_a_row()
    {
        AddPast("First battle", kind: PastArticle.Battle, views: 30_000);
        AddPast("Second battle", kind: PastArticle.Battle, views: 20_000);
        AddPast("Ghost town", kind: PastArticle.PlaceWithAPast);
        After(0);

        Assert.Equal("First battle", TellAfter(LongSilenceSeconds));
        Assert.Equal("Ghost town", TellAfter(LongSilenceSeconds));
        Assert.Equal("Second battle", TellAfter(LongSilenceSeconds));
        Assert.Equal("Utah", TellAfter(LongSilenceSeconds));
        Assert.Null(After(LongSilenceSeconds));
    }

    /// <summary>The same flight again on another day, telling and hearing every story.</summary>
    private List<string> FlyAgain(int stories)
    {
        test.StartTheApp();
        After(0);
        return [.. Enumerable.Range(0, stories).Select(_ => Heard(After(LongSilenceSeconds)!))];
    }

    private string Heard(Story story)
    {
        Told(story);
        test.Guide.MarkHeard(story.Chapter!);
        return $"{story.Places.Single().Name}, {story.Chapter!.Topic}";
    }

    [Fact]
    public void On_the_next_flights_the_new_stories_come_first_and_then_the_ones_you_heard_longest_ago()
    {
        AddPast("Mountain fire", views: 30_000);
        AddPast("Ghost town", kind: PastArticle.PlaceWithAPast);
        AddPast("Flood", views: 20_000);

        Assert.Equal(["Mountain fire, event"], FlyAgain(stories: 1));
        Assert.Equal(["Flood, event", "Ghost town, place with a past"], FlyAgain(stories: 2));
        Assert.Equal(["Utah, past", "Mountain fire, event", "Ghost town, place with a past"], FlyAgain(stories: 3));
    }

    [Fact]
    public void Never_the_same_story_twice_in_a_flight_also_when_there_is_no_other()
    {
        Assert.Equal(["Utah, past"], FlyAgain(stories: 1));
        Assert.Null(After(LongSilenceSeconds));

        Assert.Equal(["Utah, past"], FlyAgain(stories: 1));
    }

    [Fact]
    public void A_story_that_you_did_not_hear_is_still_new_on_the_next_flight()
    {
        AddPast("Mountain fire");
        After(0);
        Assert.Equal("Mountain fire", TellAfter(LongSilenceSeconds));

        Assert.Equal(["Mountain fire, event"], FlyAgain(stories: 1));
    }

    [Fact]
    public void The_list_never_gets_longer_than_the_most_it_remembers()
    {
        test.Heard.Saved = [.. Enumerable.Range(0, HeardStories.MostRemembered).Select(i => new HeardStory(new ArticleTitle("en", $"Story {i}"), PastArticle.Event))];

        FlyAgain(stories: 1);

        Assert.Equal(HeardStories.MostRemembered, test.Heard.Saved.Count);
        Assert.Equal("Story 1", test.Heard.Saved[0].Article.Title);
        Assert.Equal("Utah", test.Heard.Saved[^1].Article.Title);
    }

    [Fact]
    public void An_article_with_too_little_text_is_passed_over()
    {
        AddPast("Mostly tables", views: 90_000, characters: 2999);
        AddPast("Mountain fire");
        After(0);

        Assert.Equal("Mountain fire", TellAfter(LongSilenceSeconds));
    }

    [Theory]
    [InlineData(5.9, "Utah")]                                          // comes in reach after 87 seconds
    [InlineData(6.3, "Mountain fire")]                                 // after 99
    public void No_long_story_when_a_good_place_comes_up_within_ninety_seconds(double distanceNm, string expected)
    {
        AddPast("Mountain fire");
        test.Places.Add(WikipediaPlace("Arch", "Arch", "Wikipedia landmark", Point(distanceNm, 0), score: 50_000));
        After(0);

        Assert.Equal(expected, After(LongSilenceSeconds)!.Places.Single().Name);
    }

    [Fact]
    public void With_sights_off_a_good_place_does_not_hold_up_a_long_story()
    {
        test.Settings.Current = test.Settings.Current with { SpeaksUp = false };
        AddPast("Mountain fire");
        test.Places.Add(WikipediaPlace("Arch", "Arch", "Wikipedia landmark", Point(5.9, 0), score: 50_000));
        After(0);

        Assert.Equal("Mountain fire", After(LongSilenceSeconds)!.Places.Single().Name);
    }

    [Fact]
    public void The_story_stops_where_the_references_begin()
    {
        ArticleSection[] sections = [new("", 1, new string('x', 3000)), new("Fire", 2, "It burned."), new("See also", 2, "Other fires"), new("More", 3, "List")];

        var story = RegionChapter.StoryOf(new ArticleTitle("en", "Mountain fire"), PastArticle.Event, sections).Single();

        Assert.EndsWith("x\nFire:\nIt burned.", story.Text);
    }

    [Fact]
    public void A_long_story_keeps_its_beginning_and_its_end()
    {
        var sentences = string.Concat(Enumerable.Range(1, 3000).Select(number => $"Day {number} was long. "));

        var text = RegionChapter.StoryOf(new ArticleTitle("en", "Siege"), PastArticle.Battle, [new ArticleSection("", 1, sentences + "It ended.")]).Single().Text;

        Assert.StartsWith("Day 1 was long. Day 2", text);
        Assert.Contains(" was long.\n(...)\nDay ", text);
        Assert.EndsWith("Day 3000 was long. It ended.", text);
        Assert.InRange(text.Length, 19_900, 20_010);
    }

    [Theory]
    [InlineData(0.2, 0, "Less than a mile away to the north: Mountain fire.")]
    [InlineData(8.7, 135, "About 9 miles away to the southeast: Mountain fire.")]
    [InlineData(48, 225, "About 50 miles away to the southwest: Mountain fire.")]
    [InlineData(48, 350, "About 50 miles away to the north: Mountain fire.")]
    public void The_opening_in_words(double distanceNm, double bearing, string expected) =>
        Assert.Equal(expected, StoryOpening.OfThePast("Mountain fire", Start, Point(distanceNm, bearing), turn: 0));

    [Theory]
    [InlineData(PastArticle.Event, "born storyteller")]
    [InlineData(PastArticle.Battle, "born storyteller")]
    [InlineData(PastArticle.PlaceWithAPast, "short and plainly")]
    [InlineData(RegionChapter.Past, "region this is about")]
    public void The_kind_decides_how_it_is_told_and_the_ai_knows_the_opening(string kind, string expected)
    {
        var story = new Story([new ListedPlace { Name = "Mountain fire" }], IsFiller: true, new RegionChapter(new ArticleTitle("en", "Mountain fire"), kind, "It burned."), "This way.");

        var prompt = Prompts.ForSpeakingUp("{}", "It burned.", story);

        Assert.Contains(expected, prompt);
        Assert.Contains("I have just heard: \"This way.\"", prompt);
    }

    [Fact]
    public void Quiet_while_the_best_article_is_on_its_way_instead_of_telling_another_one()
    {
        AddPast("Less read");
        After(0);
        AddPast("Much read", views: 90_000);
        test.Clock.Advance(LongSilenceSeconds);
        test.Guide.Update(Sample(Start, 0));
        test.Guide.RunLookup(LookupKind.Wikipedia);

        Assert.Null(test.Guide.NextStory());
        Assert.Equal("Much read", After(0)!.Places.Single().Name);
    }

    [Fact]
    public void Nothing_is_fetched_when_you_do_not_want_these_stories()
    {
        AddPast("Mountain fire");
        test.Guide.Update(Sample(Start, 0));
        test.Guide.RunLookup(LookupKind.Borders);
        test.Guide.RunLookup(LookupKind.Wikipedia);
        Assert.NotNull(test.Guide.RegionToFetch());

        test.Settings.Current = test.Settings.Current with { Stories = false };

        Assert.Null(test.Guide.RegionToFetch());
    }
}
