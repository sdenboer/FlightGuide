using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Conversation;

/// <summary>Collecting the Wikipedia texts in the background, and what a question gets of them.</summary>
public class PlaceFactsTests
{
    private readonly FakeSettings settings = new() { Current = new GuideSettings { GuideMode = "api" } };
    private readonly FakeTourGuide guide = new();
    private readonly FakePlaceStore places = new();
    private readonly FakeArticleTexts articles = new();
    private readonly ListLogWriter log = new();
    private readonly FakeClock clock = new();

    private PlaceFacts Facts() => new(guide, places, articles, settings, new ActivityLog(clock, log), clock);

    /// <summary>Puts places around the plane, closest first, each with an article of the same name.</summary>
    private void Around(params string[] names)
    {
        guide.Current = guide.Current with
        {
            Around = [.. names.Select((name, i) => new ListedPlace { Name = name, Wikipedia = true, DistNm = i + 1, Clock = 12 })],
        };
        places.Add([.. names.Select(name => Article(name))]);
    }

    private static Place Article(string title, string? wikidata = null, string language = "en", double latitude = 52.09) => new(
        $"wiki:{title}", title, "Wikipedia article", PlaceSource.Wikipedia, null, [new LatLon(latitude, 5.12)], HasWikipediaArticle: true,
        Language: language, Wikidata: wikidata);

    private static void Collect(PlaceFacts facts, int steps = 10)
    {
        for (var i = 0; i < steps; i++)
        {
            facts.Step();
        }
    }

    [Fact]
    public void The_introductions_come_together_and_then_each_history()
    {
        Around("Utrecht", "Zeist");

        Collect(Facts());

        Assert.Equal(["en: Utrecht, Zeist", "en: Utrecht with history", "en: Zeist with history"], articles.Asked);
    }

    [Fact]
    public void The_article_about_the_region_comes_after_the_texts_of_the_places()
    {
        Around("Utrecht");
        guide.Region = new ArticleTitle("en", "Netherlands");

        Collect(Facts());

        Assert.Equal(["en: Utrecht", "en: Utrecht with history", "en: every section of Netherlands"], articles.Asked);
        Assert.Equal("Everything about Netherlands.", Assert.Single(guide.RegionSections).Text);
    }

    [Fact]
    public void Without_wikipedia_the_article_about_the_region_is_asked_again_later()
    {
        guide.Region = new ArticleTitle("en", "Netherlands");
        articles.Failure = new ArticlesNotAvailableException("no internet");
        var facts = Facts();

        Assert.Equal(TimeSpan.FromMinutes(1), facts.Step());
        Assert.Empty(guide.RegionSections);

        articles.Failure = null;
        facts.Step();
        Assert.Single(guide.RegionSections);
    }

    [Fact]
    public void Each_language_and_each_full_batch_is_a_request_of_its_own()
    {
        articles.MostTitlesAtOnce = 2;
        Around("A", "B", "C");
        places.WikipediaPlaces[1] = Article("B", language: "nl");
        places.Add(Article("D"));
        guide.Current = guide.Current with { Passed = [new ListedPlace { Name = "D", Wikipedia = true, DistNm = 4 }] };

        Collect(Facts(), steps: 3);

        Assert.Equal(["en: A, C", "nl: B", "en: D"], articles.Asked);
    }

    [Fact]
    public void A_text_on_the_disk_is_not_fetched_again()
    {
        Around("Utrecht");
        articles.OnDisk[new ArticleTitle("en", "Utrecht")] = new ArticleText("From the disk.", "", "");
        var facts = Facts();

        Collect(facts);

        Assert.Empty(articles.Asked);
        Assert.Equal("Utrecht: From the disk.", facts.ForQuestion(guide.Current, "What's that?", ""));
    }

    [Fact]
    public void A_question_gets_the_texts_of_at_most_three_places()
    {
        Around("A", "B", "C", "D");
        var facts = Facts();
        Collect(facts, steps: 1);

        Assert.Equal("A: About A.\n\nB: About B.\n\nC: About C.", facts.ForQuestion(guide.Current, "Tell me about this area", ""));
    }

    [Fact]
    public void The_history_of_the_place_the_pilot_names_is_fetched_first()
    {
        Around("Utrecht", "Zeist", "Houten");
        var facts = Facts();
        facts.Step();

        facts.ForQuestion(guide.Current, "Tell me about Houten", "");
        Collect(facts);

        Assert.Equal(["en: Houten with history", "en: Utrecht with history", "en: Zeist with history"], articles.Asked[1..]);
    }

    [Fact]
    public void After_removing_the_saved_texts_the_guide_still_has_those_of_this_flight()
    {
        Around("Utrecht");
        var facts = Facts();
        Collect(facts);
        var asked = articles.Asked.Count;

        articles.RemoveSaved();
        Collect(facts);

        Assert.Contains("About Utrecht.", facts.ForQuestion(guide.Current, "What's that?", ""));
        Assert.Equal(asked, articles.Asked.Count);
    }

    /// <summary>Utrecht's text is collected, then it drops out of the guide book; the guide still tracks it behind the plane.</summary>
    private PlaceFacts FactsAboutAPlaceOutsideTheGuideBook(string side = "behind on the right", double distance = 2.3)
    {
        Around("Utrecht");
        var facts = Facts();
        Collect(facts);
        guide.Current = guide.Current with { Around = [] };
        guide.Nearby["Utrecht"] = new ListedPlace { Name = "Utrecht", Side = side, DistNm = distance };
        return facts;
    }

    [Theory]
    [InlineData("behind on the right", 2.3, "Utrecht (behind on the right, 2.3 nm): About Utrecht.")]
    [InlineData("left", 12, "Utrecht (left, 12 nm): About Utrecht.")]
    [InlineData("right below", 0, "Utrecht (right below): About Utrecht.")]
    public void A_question_gets_the_side_of_a_place_that_is_not_in_the_guide_book(string side, double distance, string expected)
    {
        var facts = FactsAboutAPlaceOutsideTheGuideBook(side, distance);

        Assert.StartsWith(expected, facts.ForQuestion(guide.Current, "Tell me about Utrecht", ""));
    }

    [Fact]
    public void A_place_with_a_side_in_the_guide_book_gets_none_behind_its_name()
    {
        var facts = FactsAboutAPlaceOutsideTheGuideBook();
        guide.Current = guide.Current with { Around = [new ListedPlace { Name = "Utrecht", DistNm = 2, Side = "right" }] };

        Assert.StartsWith("Utrecht: ", facts.ForQuestion(guide.Current, "Tell me about Utrecht", ""));
    }

    [Fact]
    public void More_gets_the_side_and_speaking_up_does_not()
    {
        var facts = FactsAboutAPlaceOutsideTheGuideBook();
        var place = new ListedPlace { Name = "Utrecht", DistNm = 1 };

        Assert.StartsWith("Utrecht (behind on the right, 2.3 nm): ", facts.ForMore(new Topic([place], Messages: 2, IsCertain: true), "Utrecht."));
        Assert.StartsWith("Utrecht: ", facts.ForStory(new Story([place], IsFiller: false)));
        Assert.StartsWith("Utrecht: ", facts.ForSelected(place));
    }

    [Fact]
    public void A_place_the_guide_does_not_find_nearby_gets_no_side()
    {
        var facts = FactsAboutAPlaceOutsideTheGuideBook();
        guide.Nearby.Clear();

        Assert.StartsWith("Utrecht: ", facts.ForQuestion(guide.Current, "Tell me about Utrecht", ""));
    }

    [Fact]
    public void Before_there_is_any_text_a_question_gets_nothing_and_asks_nobody()
    {
        Around("Utrecht");

        Assert.Equal("", Facts().ForQuestion(guide.Current, "What's that?", ""));
        Assert.Empty(articles.Asked);
    }

    [Fact]
    public void Speaking_up_gets_the_text_of_its_own_place_only()
    {
        Around("Utrecht", "Zeist");
        var facts = Facts();
        Collect(facts);

        Assert.Equal("Zeist: About Zeist.\nHistory: Long ago in Zeist.", facts.ForStory(FakeTourGuide.StoryAbout("Zeist")));
    }

    [Fact]
    public void A_story_about_a_place_outside_the_guide_book_waits_for_its_text()
    {
        Around("Utrecht");
        places.Add(Article("Nijkerk"));
        var story = StoryOutsideTheGuideBook("Nijkerk");
        var facts = Facts();

        Assert.False(facts.IsReadyFor(story));
        Assert.Empty(articles.Asked);                                        // the conversation itself never waits for the internet
        facts.Step();

        Assert.True(facts.IsReadyFor(story));
        Assert.Equal("Nijkerk: About Nijkerk.\nHistory: Long ago in Nijkerk.", facts.ForStory(story));
        Assert.Equal(["en: Nijkerk with history"], articles.Asked);          // the whole text in one request
    }

    [Fact]
    public void A_story_about_a_place_without_an_article_does_not_wait_longer_than_to_find_that_out()
    {
        var story = StoryOutsideTheGuideBook("Nijkerk");
        var facts = Facts();

        Assert.False(facts.IsReadyFor(story));
        facts.Step();

        Assert.True(facts.IsReadyFor(story));
        Assert.Equal("", facts.ForStory(story));
    }

    [Fact]
    public void Without_wikipedia_a_story_waits_ten_seconds()
    {
        places.Add(Article("Nijkerk"));
        articles.Failure = new ArticlesNotAvailableException("no internet");
        var story = StoryOutsideTheGuideBook("Nijkerk");
        var facts = Facts();

        Assert.False(facts.IsReadyFor(story));
        facts.Step();
        clock.Advance(9);
        Assert.False(facts.IsReadyFor(story));
        clock.Advance(1);

        Assert.True(facts.IsReadyFor(story));
        Assert.Equal("", facts.ForStory(story));
    }

    private static Story StoryOutsideTheGuideBook(string name) => new([new ListedPlace { Name = name, DistNm = 3 }], IsFiller: true);

    [Fact]
    public void A_map_place_goes_by_its_wikidata_number_and_not_by_its_name()
    {
        guide.Current = guide.Current with { Around = [new ListedPlace { Name = "Domkerk", Wikipedia = true, DistNm = 1, Wikidata = "Q1" }] };
        places.Add(Article("Domkerk", "Q2"), Article("Sint-Maartenskathedraal", "Q1", "nl"), Article("St. Martin's Cathedral", "Q1"));

        Collect(Facts(), steps: 1);

        Assert.Equal(["en: St. Martin's Cathedral"], articles.Asked);
    }

    [Fact]
    public void Without_a_number_the_closest_article_with_the_name_counts()
    {
        guide.Current = guide.Current with { Around = [new ListedPlace { Name = "Epe", Wikipedia = true, DistNm = 1 }] };
        places.Add(Article("Epe", language: "de", latitude: 53.5), Article("Epe", language: "nl", latitude: 52.1));

        Collect(Facts(), steps: 1);

        Assert.Equal(["nl: Epe"], articles.Asked);
    }

    [Fact]
    public void When_wikipedia_asks_to_wait_it_waits_and_says_so_once()
    {
        Around("Utrecht");
        var facts = Facts();
        articles.Failure = new ArticlesNotAvailableException("Wikipedia answered 429", TimeSpan.FromMinutes(5));

        Assert.Equal(TimeSpan.FromMinutes(5), facts.Step());
        facts.Step();

        Assert.Single(log.Lines, line => line.Contains("Wikipedia answered 429"));
        Assert.Equal("", facts.ForQuestion(guide.Current, "What's that?", ""));

        articles.Failure = null;
        facts.Step();
        Assert.Equal("Utrecht: About Utrecht.", facts.ForQuestion(guide.Current, "What's that?", ""));
    }

    [Fact]
    public void Offline_it_tries_again_after_a_minute()
    {
        Around("Utrecht");
        articles.Failure = new ArticlesNotAvailableException("no internet");

        Assert.Equal(TimeSpan.FromMinutes(1), Facts().Step());
    }

    [Fact]
    public void A_selected_place_gets_its_whole_text_right_away()
    {
        places.Add(Article("Zeist"));

        var text = Facts().ForSelected(new ListedPlace { Name = "Zeist", Wikipedia = true, DistNm = 5 });

        Assert.Equal("Zeist: About Zeist.\nHistory: Long ago in Zeist.", text);
        Assert.Equal(["en: Zeist with history"], articles.Asked);
    }

    [Fact]
    public void A_selected_place_gets_its_text_however_far_it_is()
    {
        places.Add(Article("Zeist"));

        Assert.NotEmpty(Facts().ForSelected(new ListedPlace { Name = "Zeist", Wikipedia = true, DistNm = 140 }));
    }

    [Fact]
    public void More_gets_the_same_places_and_the_ones_just_named()
    {
        Around("Apeldoorn", "Epe", "Heerde", "Vaassen", "Zwolle");
        var facts = Facts();
        facts.Step();
        facts.ForQuestion(guide.Current, "What's that?", "");

        facts.ForMore(new Topic(facts.Sent, Messages: 2, IsCertain: false), "That is Zwolle, past Epe.");
        Assert.Equal(["Apeldoorn", "Epe", "Heerde", "Zwolle"], facts.Sent.Select(place => place.Name));

        facts.ForMore(new Topic([guide.Current.Around![4]], Messages: 2, IsCertain: true), "That is Zwolle, past Epe.");
        Assert.Equal(["Zwolle"], facts.Sent.Select(place => place.Name));
    }

    [Fact]
    public void An_article_to_read_is_fetched_with_its_history_unless_it_is_saved()
    {
        var saved = new ArticleTitle("en", "Epe");
        articles.OnDisk[saved] = new ArticleText("Saved.", "Saved too.", "");

        Assert.Equal(["Saved.", "Saved too."], Facts().ToRead(saved, isFull: false)!.Select(section => section.Text));
        Assert.Equal(["About Zeist.", "Long ago in Zeist."], Facts().ToRead(new ArticleTitle("en", "Zeist"), isFull: false)!.Select(section => section.Text));
        Assert.Equal(["en: Zeist with history"], articles.Asked);

        articles.Failure = new ArticlesNotAvailableException("no internet");
        Assert.Null(Facts().ToRead(new ArticleTitle("en", "Zeist"), isFull: false));
    }

    [Fact]
    public void The_whole_article_is_always_fetched_and_the_saved_text_stays()
    {
        var saved = new ArticleTitle("en", "Epe");
        articles.OnDisk[saved] = new ArticleText("Saved.", "Saved too.", "");

        Assert.Equal("Everything about Epe.", Facts().ToRead(saved, isFull: true)![0].Text);
        Assert.Equal("Saved.", articles.OnDisk[saved].Introduction);

        articles.Failure = new ArticlesNotAvailableException("no internet");
        Assert.Null(Facts().ToRead(saved, isFull: true));
    }

    [Fact]
    public void When_wikipedia_asks_to_wait_there_are_no_pictures_until_then()
    {
        var facts = Facts();
        var zeist = new ArticleTitle("en", "Zeist");
        articles.Failure = new ArticlesNotAvailableException("Wikipedia answered 429", TimeSpan.FromSeconds(51));
        Assert.Null(facts.PictureOf(zeist));
        articles.Failure = null;

        clock.Advance(50);
        Assert.Null(facts.PictureOf(zeist));
        Assert.Empty(articles.Asked);

        clock.Advance(1);
        Assert.NotNull(facts.PictureOf(zeist));
    }

    [Fact]
    public void Without_wikipedia_a_selected_place_has_no_text()
    {
        places.Add(Article("Zeist"));
        articles.Failure = new ArticlesNotAvailableException("no internet");

        Assert.Equal("", Facts().ForSelected(new ListedPlace { Name = "Zeist", Wikipedia = true, DistNm = 5 }));
        Assert.Equal("", Facts().ForSelected(new ListedPlace { Name = "Old Mill", DistNm = 5 }));
    }

    [Theory]
    [InlineData("api", "sim not running")]
    [InlineData("claude", "ok")]
    public void Without_a_flight_or_with_claude_desktop_nothing_is_fetched(string mode, string status)
    {
        Around("Utrecht");
        settings.Current = settings.Current with { GuideMode = mode };
        guide.Current = guide.Current with { Status = status };

        Collect(Facts());

        Assert.Empty(articles.Asked);
    }
}
