using FlightGuide.Builds.Fame;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Data;

namespace FlightGuide.Tests.Builds.Fame;

/// <summary>Which articles make a story about the past, with the lists of fame.json.</summary>
public sealed class PastKindsTests
{
    private const string Conflict = "Q180684", Battle = "Q178561", War = "Q198", Campaign = "Q831663", Earthquake = "Q7944";
    private const string Crime = "Q83267", PlaneCrash = "Q744913", GhostTown = "Q74047", DigSite = "Q839954", Family = "Q8436", Person = "Q5";

    private readonly PastKinds pastKinds = new(FameFile.Load().Past);

    [Theory]
    [InlineData(Earthquake, 1663, PastArticle.Event)]
    [InlineData(Conflict, 1824, PastArticle.Battle)]
    [InlineData(GhostTown, null, PastArticle.PlaceWithAPast)]
    [InlineData(DigSite, null, PastArticle.PlaceWithAPast)]
    [InlineData(Family, null, PastArticle.Event)]
    [InlineData("Q3947", null, null)]                                  // a house
    [InlineData(Earthquake, null, null)]                               // nobody knows when
    [InlineData(Earthquake, 1977, null)]
    [InlineData(PlaneCrash, 1950, null)]
    [InlineData(Crime, 1950, null)]
    public void The_kind_of_an_article_decides(string wikidataKind, int? year, string? expected) =>
        Assert.Equal(expected, pastKinds.KindOf(Article(year: year), [wikidataKind], new HashSet<string> { wikidataKind }));

    [Theory]
    [InlineData(War)]
    [InlineData(Campaign)]
    public void A_whole_war_or_campaign_did_not_happen_in_one_spot(string wikidataKind) =>
        Assert.Null(pastKinds.KindOf(Article(year: 1940), [wikidataKind], new HashSet<string> { wikidataKind, Conflict }));

    [Fact]
    public void A_battle_did_although_it_is_under_war_too() =>
        Assert.Equal(PastArticle.Battle, pastKinds.KindOf(Article(year: 1940), [Battle], new HashSet<string> { Battle, War, Campaign, Conflict }));

    [Theory]
    [InlineData("Osage Indian murders", null)]
    [InlineData("Ashland disaster", "train crash in 1887")]
    [InlineData("Bean Station bus-truck collision", null)]
    public void Crime_and_crashes_are_also_known_by_their_words(string title, string? description) =>
        Assert.Null(pastKinds.KindOf(Article(title, description, year: 1887), [Conflict], new HashSet<string> { Conflict }));

    [Theory]
    [InlineData("eruption in 1886", PastArticle.Event)]
    [InlineData("explorer (1901-1998)", null)]
    public void Without_a_year_of_its_own_the_latest_year_in_the_words_counts(string description, string? expected) =>
        Assert.Equal(expected, pastKinds.KindOf(Article(description: description), [Earthquake], new HashSet<string> { Earthquake }));

    [Fact]
    public void A_person_only_when_Wikipedia_calls_the_article_an_event()
    {
        var person = new HashSet<string> { Person };
        Assert.Equal(PastArticle.Event, pastKinds.KindOf(Article(type: "event"), [Person], person));
        Assert.Null(pastKinds.KindOf(Article(type: "landmark"), [Person], person));
    }

    [Fact]
    public void A_city_with_a_dig_is_not_only_past() =>
        Assert.Null(pastKinds.KindOf(Article(type: "city"), [DigSite], new HashSet<string> { DigSite }));

    [Theory]
    [InlineData("nl", 9000, 5000)]
    [InlineData("en", 7999, 5000)]
    [InlineData("en", 9000, 4999)]
    public void Only_a_long_English_article_that_is_read(string language, long length, double views) =>
        Assert.Null(pastKinds.KindOf(Article(language: language, length: length, views: views), [GhostTown], new HashSet<string> { GhostTown }));

    private static ScoredArticle Article(
        string title = "Article", string? description = null, int? year = null, string type = "landmark", string language = "en", long length = 8000, double views = 5000) =>
        new()
        {
            PageId = 1, Title = title, Where = new LatLon(52, 5), WikipediaType = type, Description = description, Year = year, Language = language, Length = length, Views = views,
        };
}
