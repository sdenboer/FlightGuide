using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Data;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Data;

/// <summary>The peaks around you are searched once for a wider area, and that never changes which ones are found, or their order.</summary>
public sealed class PeaksOnceTests : IDisposable
{
    private const double SkylineNm = 40;

    private readonly TempData data = new();

    public PeaksOnceTests()
    {
        // A grid of peaks every 12 nm, all as high, out to beyond the wider area; and some places that are no peak.
        var peaks = from east in Enumerable.Range(-6, 13)
                    from north in Enumerable.Range(-6, 13)
                    let spot = EarthMath.Project(EarthMath.Project(Start, 90, 12 * east), 0, 12 * north)
                    select ($"osm:node:{east}/{north}", $"Peak {east}/{north}", (east + north) % 7 == 0 ? "place village" : "natural peak",
                        new[] { spot }, (string?)"""{"ele": "3000", "wiki": 1}""");
        data.MakeMap([.. peaks]);
    }

    public void Dispose() => data.Dispose();

    [Fact]
    public void Nearby_the_peaks_are_not_searched_again()
    {
        var store = data.Store;

        var first = store.MapPeaksIn(Around(Point(0, 0)));
        var second = store.MapPeaksIn(Around(Point(1, 0)));

        Assert.Same(first[first.Count / 2], second.Single(peak => peak.Name == first[first.Count / 2].Name));
    }

    [Fact]
    public void Along_a_flight_the_same_peaks_in_the_same_order_as_a_new_search()
    {
        var store = data.Store;
        for (var flownNm = 0; flownNm <= 60; flownNm++)
        {
            var box = Around(Point(flownNm, 60));

            Assert.Equal(data.Store.MapPeaksIn(box), store.MapPeaksIn(box));
        }
    }

    [Fact]
    public void A_plane_that_was_moved_far_away_gets_the_peaks_there()
    {
        var store = data.Store;
        store.MapPeaksIn(Around(Start));

        Assert.Empty(store.MapPeaksIn(Around(Point(500, 0))));
        Assert.Equal(data.Store.MapPeaksIn(Around(Start)), store.MapPeaksIn(Around(Start)));
    }

    [Fact]
    public void A_changed_map_is_searched_again()
    {
        var store = data.Store;
        store.MapPeaksIn(Around(Start));

        data.DeleteMap();
        data.MakeMap(("osm:node:1", "New Peak", "natural peak", [Point(2, 0)], """{"ele": "3000"}"""));

        Assert.Equal(["New Peak"], store.MapPeaksIn(Around(Start)).Select(peak => peak.Name));
    }

    private static MapBox Around(LatLon spot) => EarthMath.BoxAround([spot], SkylineNm);
}
