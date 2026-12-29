using FlightGuide.Core.Domain.Geography;
using FlightGuide.Data;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Filters;

/// <summary>
/// Wikipedia events join a tour by the types Wikidata gives them, through the catalog's filters by Wikidata type. An event
/// with no type that a ticked filter takes stays a plain event, too vague to add a place on its own.
/// </summary>
public sealed class WikidataTypeFilterTests : IDisposable
{
    private const string Battle = "Q178561";
    private const string SportsCompetition = "Q13406554";
    private const string AviationAccident = "Q744913";

    private readonly TempData data = new();

    public WikidataTypeFilterTests()
    {
        data.MakeWikipedia(
            (1, "Battle of Arnhem", Point(8, 0), "event", 40000),
            (2, "BMX World Championships 2021", Point(8, 5), "event", 3000),
            (3, "Some Air Crash", Point(9, 0), "event", 2000),
            (4, "Some Riddle", Point(9, 5), "event", 1000));
    }

    public void Dispose() => data.Dispose();

    private static MapBox Box => EarthMath.BoxAround([Start], 20);

    private void WithTypes() => data.AddWikidataTypes(
        (1, "Q1", [Battle, "Q1190554"]),
        (2, "Q2", [SportsCompetition]),
        (3, "Q3", ["Q3002150", AviationAccident]));

    private SqlitePlaceStore Store() =>
        new(data.MapPath, data.WikipediaPath, FilterCatalogFile.Load());

    private Dictionary<string, (string? Filter, bool HasBroadType)> Found(SqlitePlaceStore store, params string[] ticked) =>
        store.WikipediaPlacesIn(Box, ticked.ToHashSet()).ToDictionary(place => place.Name, place => (place.Filter, place.HasBroadType));

    [Fact]
    public void An_event_joins_the_tour_whose_wikidata_type_it_has()
    {
        WithTypes();

        var found = Found(Store(), "w_ev_war");

        Assert.Equal(("w_ev_war", false), found["Battle of Arnhem"]);
        Assert.True(found["BMX World Championships 2021"].HasBroadType);           // a sports event is no military event
        Assert.True(found["Some Riddle"].HasBroadType);                            // no type at all
    }

    [Fact]
    public void A_narrower_type_counts_as_the_broader_one()
    {
        WithTypes();

        var found = Found(Store(), "w_ev_air");

        Assert.Equal(("w_ev_air", false), found["Some Air Crash"]);           // an aircraft crash is an aviation accident
    }

    [Fact]
    public void Each_tour_takes_its_own_events()
    {
        WithTypes();

        var found = Found(Store(), "w_ev_sports");

        Assert.Equal(("w_ev_sports", false), found["BMX World Championships 2021"]);
        Assert.True(found["Battle of Arnhem"].HasBroadType);
    }

    [Fact]
    public void Without_a_filter_every_typed_event_is_a_place()
    {
        WithTypes();

        var found = Store().WikipediaPlacesIn(Box, null).ToDictionary(place => place.Name, place => (place.Filter, place.HasBroadType));

        Assert.Equal(("w_ev_war", false), found["Battle of Arnhem"]);
        Assert.Equal(("w_ev_sports", false), found["BMX World Championships 2021"]);
        Assert.True(found["Some Riddle"].HasBroadType);
    }

    [Fact]
    public void Events_without_a_wikidata_type_count_for_their_fame_only()
    {
        var found = Found(Store(), "w_ev_war");

        Assert.All(found.Values, place => Assert.True(place.HasBroadType));
        Assert.Equal(4, found.Count);
    }
}
