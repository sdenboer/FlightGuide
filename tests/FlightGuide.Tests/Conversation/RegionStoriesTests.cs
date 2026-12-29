using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Conversation;

/// <summary>After a long silence the guide tells about the province, state or country you are over, when you want that.</summary>
public class RegionStoriesTests
{
    private const double LongSilenceSeconds = 10 * 60;
    private const double SouthOfTheBorder = 36;

    private static readonly Locality Utah = new("United States of America", "Utah", "state");

    private readonly TestGuide test = new();

    public RegionStoriesTests()
    {
        test.Settings.Filters = TempData.Catalog.Resolve(new SavedFilterChoices("sightseeing", "national", SavedFilterChoices.Nothing.MyTours));
        test.Settings.Current = test.Settings.Current with { Stories = true };
        Over(Utah);
    }

    private void Over(Locality where) => test.Regions.Answer = where;

    private void AddArticle(string title, string? wikidata = null, LatLon? spot = null, string kind = PlaceKind.Area) =>
        test.Places.Add(WikipediaPlace(title, title, "Wikipedia adm1st", spot ?? Start, kind: kind) with { Wikidata = wikidata });

    /// <summary>Flies on for a while; what the guide should tell about then.</summary>
    private Story? After(double seconds, bool onGround = false)
    {
        test.Clock.Advance(seconds);
        test.Guide.Update(Sample(Start, 0) with { OnGround = onGround });
        test.Guide.RunLookup(LookupKind.Borders);
        test.LookAround();
        return test.Guide.NextStory();
    }

    private string? NameAfterALongSilence()
    {
        After(0);
        return After(LongSilenceSeconds)?.Places.Single().Name;
    }

    private string TellAfter(double seconds)
    {
        var story = After(seconds)!;
        Tell(story);
        return story.Places.Single().Name;
    }

    /// <summary>The guide tells it, as VoiceChat does.</summary>
    private void Tell(Story story)
    {
        test.Guide.MarkTold(story);
        test.Guide.GuideIsTalking(story);
    }

    [Fact]
    public void After_a_long_silence_the_guide_tells_about_the_state()
    {
        AddArticle("Utah", "Q829");

        Assert.Null(After(0));
        Assert.Null(After(LongSilenceSeconds - 1));
        var story = After(1)!;

        Assert.Equal("Utah", story.Places.Single().Name);
        Assert.Null(story.Places.Single().DistNm);                  // you are over it: there is no side to look at
        Assert.Equal(new ArticleTitle("en", "Utah"), story.Chapter!.Article);
        Assert.True(story.IsFiller);
    }

    [Fact]
    public void Nothing_about_the_region_with_stories_off()
    {
        test.Settings.Current = test.Settings.Current with { Stories = false };
        AddArticle("Utah");

        Assert.Null(NameAfterALongSilence());
        Assert.Equal(0, test.Places.AreaArticlesAsked);
    }

    [Theory]
    [InlineData(5 * 60)]
    [InlineData(10 * 60)]
    public void The_next_story_comes_after_as_many_quiet_minutes_as_you_chose_whatever_the_guide_said_last(int seconds)
    {
        test.Settings.Current = test.Settings.Current with { StoryAfterSeconds = seconds };
        AddArticle("Utah", "Q829");
        AddArticle("United States of America", "Q30");
        After(0);
        Assert.Null(After(seconds - 1));
        Tell(After(1)!);

        After(seconds - 1);
        test.Guide.GuideIsTalking(null);                           // an answer

        Assert.Null(After(seconds - 1));
        Assert.NotNull(After(1));
    }

    [Fact]
    public void The_pause_between_places_does_not_hold_up_a_story()
    {
        test.Settings.Current = test.Settings.Current with { SpeaksUpSeconds = 10 * 60, StoryAfterSeconds = 5 * 60 };
        AddArticle("Utah");
        After(0);
        test.Guide.GuideIsTalking(null);

        Assert.Null(After(5 * 60 - 1));
        Assert.Equal("Utah", After(1)?.Places.Single().Name);
    }

    [Fact]
    public void With_sights_off_you_hear_the_stories_and_nothing_about_the_places()
    {
        test.Settings.Current = test.Settings.Current with { SpeaksUp = false };
        test.Places.Add(WikipediaPlace("Big Castle", "Big Castle", "Wikipedia landmark", Point(1, 0), score: 50_000));
        AddArticle("Utah");

        Assert.Null(After(0));
        Assert.Equal("Utah", After(LongSilenceSeconds)?.Places.Single().Name);
    }

    [Fact]
    public void Each_region_once_a_flight_and_then_the_country()
    {
        AddArticle("Utah", "Q829");
        AddArticle("United States of America", "Q30");
        After(0);

        Tell(After(LongSilenceSeconds)!);
        var second = After(LongSilenceSeconds)!;
        Tell(second);

        Assert.Equal("United States of America", second.Places.Single().Name);
        Assert.Null(After(LongSilenceSeconds));
        Assert.Null(After(LongSilenceSeconds));
    }

    [Fact]
    public void A_place_always_comes_first()
    {
        AddArticle("Utah");
        After(0);
        test.Places.Add(WikipediaPlace("Big Castle", "Big Castle", "Wikipedia landmark", Point(1, 0), score: 50_000));

        Assert.Equal("Big Castle", After(LongSilenceSeconds)?.Places.Single().Name);
    }

    [Fact]
    public void Quiet_on_the_ground()
    {
        AddArticle("Utah");
        After(0);

        Assert.Null(After(LongSilenceSeconds, onGround: true));
    }

    [Theory]
    [InlineData("Lagos", "state", "Lagos State")]
    [InlineData("Utrecht", "province", "Utrecht (province)")]
    [InlineData("Bern", "canton", "Canton of Bern")]
    [InlineData("Karaganda", "region", "Karaganda Region")]
    [InlineData("Brno", "voivodeship|province", "Brno Province")]
    public void The_title_with_the_type_comes_before_the_bare_name(string region, string type, string title)
    {
        Over(new Locality("Somewhere", region, type));
        AddArticle(region);
        AddArticle(title);

        Assert.Equal(title, NameAfterALongSilence());
    }

    [Fact]
    public void The_wikidata_numbers_find_the_articles_whatever_their_titles_are()
    {
        Over(new Locality("United States of America", "Georgia", "state", Wikidata: "Q1428", CountryWikidata: "Q30"));
        AddArticle("Georgia (U.S. state)", "Q1428");
        AddArticle("United States", "Q30");
        After(0);

        var first = After(LongSilenceSeconds)!;
        Tell(first);

        Assert.Equal("Georgia (U.S. state)", first.Places.Single().Name);
        Assert.Equal("United States", After(LongSilenceSeconds)?.Places.Single().Name);
    }

    [Fact]
    public void The_number_comes_before_the_title()
    {
        Over(new Locality("Niger", "Dosso", "department", Wikidata: "Q850163"));
        AddArticle("Dosso Department", "Q1250962");
        AddArticle("Dosso Region", "Q850163");

        Assert.Equal("Dosso Region", NameAfterALongSilence());
    }

    [Fact]
    public void Without_an_article_with_the_number_the_title_still_counts()
    {
        Over(new Locality("Canada", "British Columbia", "province", Wikidata: "Q1974"));
        AddArticle("British Columbia", "Q1973");

        Assert.Equal("British Columbia", NameAfterALongSilence());
    }

    [Fact]
    public void Never_an_article_with_the_number_that_is_about_a_place_somewhere_else()
    {
        test.Regions.AnswerAt = latitude => latitude <= SouthOfTheBorder ? new Locality("Mexico", "Sonora", "state") : null;
        Over(new Locality("United States of America", "Utah", "state", Wikidata: "Q829"));
        AddArticle("Wrong number", "Q829", new LatLon(SouthOfTheBorder, -113));

        Assert.Null(NameAfterALongSilence());
    }

    [Fact]
    public void Never_an_article_with_the_number_that_is_not_about_an_area()
    {
        Over(new Locality("United States of America", "Utah", "state", Wikidata: "Q829"));
        AddArticle("Some town", "Q829", kind: PlaceKind.Town);

        Assert.Null(NameAfterALongSilence());
    }

    [Fact]
    public void Of_an_abolished_province_only_the_country()
    {
        Over(new Locality("Nepal", "Bagmati Zone", "zone", Wikidata: "Q804080", CountryWikidata: "Q837", IsAbolished: true));
        AddArticle("Bagmati Zone", "Q804080");
        AddArticle("Nepal", "Q837");

        Assert.Equal("Nepal", NameAfterALongSilence());
    }

    [Fact]
    public void Never_the_city_with_the_name_of_the_region()
    {
        Over(new Locality("Nigeria", "Lagos", "state"));
        AddArticle("Lagos", kind: PlaceKind.Town);

        Assert.Null(NameAfterALongSilence());
    }

    [Fact]
    public void Never_a_region_with_the_same_name_somewhere_else()
    {
        test.Regions.AnswerAt = latitude => latitude <= SouthOfTheBorder ? new Locality("Mexico", "Utah", "state") : null;
        AddArticle("Utah", spot: new LatLon(SouthOfTheBorder, -113));

        Assert.Null(NameAfterALongSilence());
    }

    [Fact]
    public void Landscapes_come_first_the_smallest_before_the_big_one_and_then_the_state_and_the_country()
    {
        test.Regions.Landscapes = _ => ["Q2", "Q1"];
        AddArticle("Great Basin", "Q1", kind: PlaceKind.Sight);
        AddArticle("Wasatch Range", "Q2", kind: PlaceKind.Sight);
        AddArticle("Utah", "Q829");
        AddArticle("United States of America", "Q30");
        After(0);

        Assert.Equal("Wasatch Range", TellAfter(LongSilenceSeconds));
        Assert.Equal("Great Basin", TellAfter(LongSilenceSeconds));
        Assert.Equal("Utah", TellAfter(LongSilenceSeconds));
        Assert.Equal("United States of America", TellAfter(LongSilenceSeconds));
        Assert.Null(After(LongSilenceSeconds));
    }

    [Fact]
    public void The_topics_take_turns_the_landscape_before_the_state_and_the_land_comes_last()
    {
        test.Regions.Landscapes = _ => ["Q1"];
        AddArticle("Great Basin", "Q1", kind: PlaceKind.Sight);
        AddArticle("Utah", "Q829");
        test.Articles.Sections["Great Basin"] = [Section("History"), Section("Geology")];
        test.Articles.Sections["Utah"] = [Section("History"), Section("Wildlife")];
        After(0);

        Assert.Equal("Great Basin, past", TellChapterAfter(LongSilenceSeconds));
        Assert.Equal("Utah, nature", TellChapterAfter(LongSilenceSeconds));
        Assert.Equal("Utah, past", TellChapterAfter(LongSilenceSeconds));
        Assert.Equal("Great Basin, land", TellChapterAfter(LongSilenceSeconds));
        Assert.Null(After(LongSilenceSeconds));
    }

    [Fact]
    public void Quiet_as_long_as_the_article_is_not_fetched()
    {
        AddArticle("Utah", "Q829");
        test.Clock.Advance(LongSilenceSeconds);
        test.Guide.Update(Sample(Start, 0));
        test.Guide.RunLookup(LookupKind.Borders);
        test.Guide.RunLookup(LookupKind.Wikipedia);
        test.Guide.NextStory();
        test.Clock.Advance(LongSilenceSeconds);

        Assert.Null(test.Guide.NextStory());
        Assert.Equal(new ArticleTitle("en", "Utah"), test.Guide.RegionToFetch());
    }

    private static ArticleSection Section(string title) => new(title, 2, new string('x', 600));

    private string TellChapterAfter(double seconds)
    {
        var story = After(seconds)!;
        Tell(story);
        return $"{story.Places.Single().Name}, {story.Chapter!.Topic}";
    }

    [Fact]
    public void A_landscape_that_you_fly_into_is_found_without_crossing_a_border()
    {
        AddArticle("Wasatch Range", "Q2", kind: PlaceKind.Sight);
        After(0);
        test.Regions.Landscapes = _ => ["Q2"];

        Assert.Equal("Wasatch Range", After(LongSilenceSeconds)?.Places.Single().Name);
    }

    [Fact]
    public void Never_a_landscape_with_the_number_of_a_place_outside_it()
    {
        test.Regions.Landscapes = latitude => latitude <= SouthOfTheBorder ? [] : ["Q2"];
        AddArticle("Some mountain far away", "Q2", new LatLon(SouthOfTheBorder, -113), PlaceKind.Sight);

        Assert.Null(NameAfterALongSilence());
    }

    [Fact]
    public void Never_a_hidden_landscape()
    {
        test.Settings.Current = test.Settings.Current with { HiddenPlaces = [new HiddenPlace("Wasatch Range")] };
        test.Regions.Landscapes = _ => ["Q2"];
        AddArticle("Wasatch Range", "Q2", kind: PlaceKind.Sight);

        Assert.Null(NameAfterALongSilence());
    }

    [Fact]
    public void Quiet_over_the_sea()
    {
        test.Regions.Landscapes = _ => ["Q2"];
        AddArticle("Wasatch Range", "Q2", kind: PlaceKind.Sight);
        Over(Locality.OverTheSea);
        AddArticle("Utah");

        Assert.Null(NameAfterALongSilence());
    }

    [Fact]
    public void The_articles_are_looked_up_once_for_each_region()
    {
        After(0);
        After(5);
        Assert.Equal(1, test.Places.AreaArticlesAsked);

        Over(new Locality("United States of America", "Arizona", "state"));
        After(5);
        Assert.Equal(2, test.Places.AreaArticlesAsked);
    }
}
