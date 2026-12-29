using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Data;

/// <summary>
/// The towns and airports around you are searched once for a wider area, and that never changes which ones are found, or their order.
/// </summary>
public sealed class TownsOnceTests : IDisposable
{
    private const string Towns = "towns";
    private const string Airports = "airports";
    private const double TownsNm = 15;

    private readonly TempData data = new();

    public TownsOnceTests()
    {
        // Every 6 nm a town, an airport or something else, out to beyond the wider area. Some are outlines that reach into the next box.
        var places = from east in Enumerable.Range(-5, 11)
                     from north in Enumerable.Range(-5, 11)
                     let spot = EarthMath.Project(EarthMath.Project(Start, 90, 6 * east), 0, 6 * north)
                     let type = (((east * 3) + north + 100) % 5) switch { 0 or 1 => "place town", 2 => "aeroway aerodrome", 3 => "place city", _ => "natural peak" }
                     let points = (east + north) % 3 == 0 ? new[] { spot, EarthMath.Project(spot, 45, 3) } : [spot]
                     select ($"osm:node:{east}/{north}", $"{type} {east}/{north}", type, points, (string?)null);
        data.MakeMap([.. places]);
    }

    public void Dispose() => data.Dispose();

    [Theory]
    [InlineData(Towns)]
    [InlineData(Airports)]
    public void Nearby_they_are_not_searched_again(string filter)
    {
        var store = data.Store;

        var first = store.MapPlacesAround(Around(Start), filter);
        var second = store.MapPlacesAround(Around(Point(1, 0)), filter);

        var middle = first[first.Count / 2];
        Assert.Same(middle, second.Single(place => place.Id == middle.Id));
    }

    [Theory]
    [InlineData(Towns)]
    [InlineData(Airports)]
    public void Along_a_flight_the_same_places_in_the_same_order_as_a_new_search(string filter)
    {
        var store = data.Store;
        for (var flownNm = 0.0; flownNm <= 30; flownNm += 1)
        {
            var box = Around(Point(flownNm, 60));

            Assert.Equal(Told(data.Store.MapPlacesIn(box, new HashSet<string> { filter })), Told(store.MapPlacesAround(box, filter)));
        }
    }

    [Fact]
    public void Towns_and_airports_do_not_get_mixed_up()
    {
        var store = data.Store;

        Assert.All(store.MapPlacesAround(Around(Start), Towns), place => Assert.StartsWith("place ", place.Type));
        Assert.All(store.MapPlacesAround(Around(Start), Airports), place => Assert.Equal("aeroway aerodrome", place.Type));
        Assert.All(store.MapPlacesAround(Around(Start), Towns), place => Assert.StartsWith("place ", place.Type));
    }

    [Fact]
    public void A_changed_map_is_searched_again()
    {
        var store = data.Store;
        store.MapPlacesAround(Around(Start), Towns);

        data.DeleteMap();
        data.MakeMap(("osm:node:1", "New Town", "place town", [Point(2, 0)], null));

        Assert.Equal(["New Town"], store.MapPlacesAround(Around(Start), Towns).Select(place => place.Name));
    }

    [Fact]
    public void Without_a_map_it_says_so()
    {
        data.DeleteMap();

        Assert.Throws<DataNotBuiltException>(() => data.Store.MapPlacesAround(Around(Start), Towns));
    }

    /// <summary>Everything about the place, with its points one by one.</summary>
    private static IEnumerable<string> Told(IEnumerable<Place> places) =>
        places.Select(place => $"{place with { Points = [] }} {string.Join(" ", place.Points)}");

    private static MapBox Around(LatLon spot) => EarthMath.BoxAround([spot], TownsNm);
}
