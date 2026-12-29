using FlightGuide.Builds.Fame;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Data;

namespace FlightGuide.Tests.Builds.Fame;

/// <summary>Which kind of place an article is, with a small made-up tree of Wikidata kinds.</summary>
public class PlaceKindsTests
{
    private const string Castle = "Q23413";
    private const string Town = "Q3957";
    private const string Business = "Q4830453";
    private const string Occurrence = "Q1190554";
    private const string Battle = "Q178561";

    private static readonly Dictionary<string, IReadOnlyList<string>> Tree = new()
    {
        ["Q900001"] = [Castle],                             // moated castle: a castle, one step up
        ["Q900002"] = ["Q900001", Business],                // castle hotel chain: business is nearer than castle
        ["Q900003"] = [Business, Town],                     // both one step up: town is first in the table
        ["Q900004"] = ["Q900005"],                          // four steps below castle
        ["Q900005"] = ["Q900006"],
        ["Q900006"] = ["Q900007"],
        ["Q900007"] = [Castle],
        ["Q900008"] = ["Q900009"],                          // goes round in circles, and nowhere
        ["Q900009"] = ["Q900008"],
        [Battle] = [Occurrence],
    };

    private static readonly PlaceKinds Kinds = new(FameFile.Load(), Tree);

    [Theory]
    [InlineData("Q900001", "sight")]
    [InlineData("Q900002", "no")]
    [InlineData("Q900003", "town")]
    [InlineData("Q900004", "sight")]
    [InlineData("Q900008", "no")]
    [InlineData("Q900001 Q3957", "town")]                   // more than one answer: the first in the table
    public void The_nearest_kind_wins_and_the_table_breaks_ties(string own, string kind)
    {
        Assert.Equal(kind, Kinds.KindOf(own.Split(' '), worldHeritage: false, "landmark"));
    }

    [Theory]
    [InlineData("city", "town")]
    [InlineData("landmark", "sight")]
    [InlineData("edu", "no")]
    [InlineData("", "no")]
    public void Without_a_wikidata_kind_wikipedias_own_type_decides(string wikipediaType, string kind)
    {
        Assert.Equal(kind, Kinds.KindOf([], worldHeritage: false, wikipediaType));
    }

    [Fact]
    public void World_heritage_is_always_something_to_see()
    {
        Assert.Equal("sight", Kinds.KindOf([Business], worldHeritage: true, ""));
        Assert.Equal("town", Kinds.KindOf([Town], worldHeritage: true, ""));
    }

    [Fact]
    public void A_place_fits_the_tours_of_the_kinds_at_most_three_steps_up()
    {
        Assert.Equal(["history", "architecture"], Kinds.TagsOf(["Q900001"], "sight", onAtlasObscura: false));
        Assert.Empty(Kinds.TagsOf(["Q900004"], "sight", onAtlasObscura: false));
        Assert.Equal(["curiosities"], Kinds.TagsOf(["Q900004"], "sight", onAtlasObscura: true));
        Assert.Empty(Kinds.TagsOf([Castle], "hospital", onAtlasObscura: true));
        Assert.Empty(Kinds.TagsOf([Town], "town", onAtlasObscura: true));
    }

    [Fact]
    public void A_company_fits_no_tour_and_an_event_does()
    {
        Assert.Empty(Kinds.TagsOf(["Q900002"], "no", onAtlasObscura: false));             // a business that is also a castle
        Assert.Equal(["history", "military"], Kinds.TagsOf([Battle], "no", onAtlasObscura: false));
        Assert.True(Kinds.IsEvent([Battle], "no"));
        Assert.False(Kinds.IsEvent([Castle], "sight"));
    }

    [Theory]
    [InlineData(600, "Kinderdijk windmills", 0.01, "sight", "no", 150)]
    [InlineData(0, "Kinderdijk windmills", 0.01, "sight", "no", 150)]                     // population not known
    [InlineData(20_000, "Kinderdijk windmills", 0.01, "town", "sight", 100)]              // too big
    [InlineData(600, "Windmills of Kinderdijk", 0.01, "town", "sight", 100)]              // another name
    [InlineData(600, "Kinderdijk windmills", 0.1, "town", "sight", 100)]                  // 6 nm away
    public void A_small_town_with_the_name_of_its_world_heritage_becomes_the_sight(
        long population, string sightName, double degreesAway, string townBecomes, string sightBecomes, double views)
    {
        var town = Article(1, "Kinderdijk", 51.88, "town", 100);
        town.Population = population;
        var sight = Article(2, sightName, 51.88 + degreesAway, "sight", 50);
        sight.WorldHeritage = true;

        Kinds.JoinHeritageTowns([town, sight]);

        Assert.Equal((townBecomes, sightBecomes, views), (town.Kind, sight.Kind, town.Views));
    }

    private static ScoredArticle Article(long id, string title, double latitude, string kind, double views) =>
        new() { PageId = id, Title = title, Where = new LatLon(latitude, 4.65), WikipediaType = "", Kind = kind, Views = views };
}
