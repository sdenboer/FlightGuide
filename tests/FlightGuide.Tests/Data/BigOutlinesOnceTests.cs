using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Data;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Data;

/// <summary>The outline of a huge island is read from the map once while you are near, and that never changes what is found.</summary>
public sealed class BigOutlinesOnceTests : IDisposable
{
    private const string Islands = "islands";
    private static readonly MapBox Here = EarthMath.BoxAround([Start], 20);

    private readonly TempData data = new();

    public BigOutlinesOnceTests()
    {
        data.MakeMap(
            ("osm:node:1", "First Village", "place village", [Point(2, 0)], null),
            ("osm:relation:2", "Big Island", "place island", Circle(Start, 10, 600), """{"wiki": 1}"""),
            ("osm:relation:3", "Small Island", "place island", Circle(Start, 3, 20), null),
            ("osm:node:4", "Last Village", "place village", [Point(4, 0)], null));
        data.TagWithWikidata("osm:relation:2", "Q2");
    }

    public void Dispose() => data.Dispose();

    [Fact]
    public void A_big_outline_is_read_once_and_a_small_one_every_time()
    {
        var store = data.Store;

        var first = store.MapPlacesIn(Here, null);
        var second = store.MapPlacesIn(Here, null);

        Assert.Same(Named(first, "Big Island").Points, Named(second, "Big Island").Points);
        Assert.NotSame(Named(first, "Small Island").Points, Named(second, "Small Island").Points);
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(Islands, null, null)]
    [InlineData("villages", null, null)]
    [InlineData("villages", null, "Q2")]
    [InlineData("villages", null, "Q3")]
    [InlineData(null, "island", null)]
    [InlineData(null, "village", null)]
    public void The_same_places_in_the_same_order_as_without_remembering(string? filter, string? nameContains, string? wikidata)
    {
        HashSet<string>? filters = filter is null ? null : [filter];
        HashSet<string>? numbers = wikidata is null ? null : [wikidata];
        var store = data.Store;
        store.MapPlacesIn(Here, null);

        var found = store.MapPlacesIn(Here, filters, nameContains, numbers);

        Assert.Equal(Told(data.Store.MapPlacesIn(Here, filters, nameContains, numbers)), Told(found));
    }

    [Fact]
    public void A_big_outline_outside_the_box_is_not_found()
    {
        var store = data.Store;
        store.MapPlacesIn(Here, null);

        Assert.Empty(store.MapPlacesIn(EarthMath.BoxAround([Point(100, 0)], 20), null));
    }

    [Fact]
    public void A_changed_map_is_read_again()
    {
        var store = data.Store;
        store.MapPlacesIn(Here, null);

        data.DeleteMap();
        data.MakeMap(("osm:node:1", "Other", "place village", [Point(2, 0)], null), ("osm:relation:9", "Other Island", "place island", Circle(Start, 8, 700), null));

        Assert.Equal(["Other", "Other Island"], store.MapPlacesIn(Here, null).Select(place => place.Name));
        Assert.Equal(700, Named(store.MapPlacesIn(Here, null), "Other Island").Points.Count);
    }

    [Fact]
    public void Lookups_at_the_same_time_all_find_the_same()
    {
        var store = data.Store;
        MapBox[] boxes = [Here, EarthMath.BoxAround([Point(9, 90)], 2), EarthMath.BoxAround([Point(100, 0)], 20)];
        var expected = boxes.Select(box => Told(data.Store.MapPlacesIn(box, null)).ToList()).ToList();

        Parallel.For(0, 300, question => Assert.Equal(expected[question % 3], Told(store.MapPlacesIn(boxes[question % 3], null))));
    }

    private static Place Named(IEnumerable<Place> places, string name) => places.Single(place => place.Name == name);

    /// <summary>Everything about the places, as text: two records with a list are never equal.</summary>
    private static IEnumerable<string> Told(IEnumerable<Place> places) =>
        places.Select(place => $"{place with { Points = [] }} {string.Join(' ', place.Points)}");

    private static LatLon[] Circle(LatLon middle, double radiusNm, int points) =>
        [.. Enumerable.Range(0, points).Select(i => EarthMath.Project(middle, 360.0 * i / points, radiusNm))];
}
