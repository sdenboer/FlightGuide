using FlightGuide.Core.Domain.Places;
using FlightGuide.Data;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Data;

public class RegionMapTests
{
    private static readonly Locality Utah = new("United States of America", "Utah", "state");

    [Fact]
    public void Inside_a_region_and_over_the_sea_outside()
    {
        double[] square = [-114.0, 36.0, -112.0, 36.0, -112.0, 38.0, -114.0, 38.0, -114.0, 36.0];
        var map = new BorderMap([new BorderOutline(new AreaOutline(36.0, -114.0, 38.0, -112.0, [[square]]), Utah)], landscapes: []);

        Assert.Equal(Utah, map.WhereIs(37.0, -113.0));
        Assert.Equal(Locality.OverTheSea, map.WhereIs(40.0, -113.0));
    }

    [Fact]
    public void A_hole_in_a_region_is_not_part_of_it()
    {
        double[] outer = [-114.0, 36.0, -112.0, 36.0, -112.0, 38.0, -114.0, 38.0, -114.0, 36.0];
        double[] hole = [-113.5, 36.5, -112.5, 36.5, -112.5, 37.5, -113.5, 37.5, -113.5, 36.5];
        var map = new BorderMap([new BorderOutline(new AreaOutline(36.0, -114.0, 38.0, -112.0, [[outer, hole]]), Utah)], landscapes: []);

        Assert.Equal(Locality.OverTheSea, map.WhereIs(37.0, -113.0));
        Assert.Equal(Utah, map.WhereIs(36.2, -113.9));
    }

    [Theory]
    [InlineData(37.0, -113.0, "small", "big")]
    [InlineData(38.01, -113.0, "big")]
    [InlineData(37.99, -113.0, "small", "big")]
    [InlineData(41.0, -113.0)]
    public void All_landscapes_at_a_point_the_smallest_first(double latitude, double longitude, params string[] expected)
    {
        double[] small = [-114.0, 36.0, -112.0, 36.0, -112.0, 38.0, -114.0, 38.0, -114.0, 36.0];
        double[] big = [-116.0, 35.0, -110.0, 35.0, -110.0, 40.0, -116.0, 40.0, -116.0, 35.0];
        var smallOne = new LandscapeOutline(new AreaOutline(36.0, -114.0, 38.0, -112.0, [[small]]), "small");
        var bigOne = new LandscapeOutline(new AreaOutline(35.0, -116.0, 40.0, -110.0, [[big]]), "big");
        var map = new BorderMap(regions: [], [smallOne, bigOne]);

        Assert.Equal(expected, map.LandscapesAt(latitude, longitude));
        Assert.Equal(Locality.OverTheSea, map.WhereIs(latitude, longitude));
    }

    [Fact]
    public void Borders_that_are_not_downloaded_yet_say_so()
    {
        var store = new JsonRegionStore(Path.Combine(Path.GetTempPath(), "does-not-exist", "regions.json"));

        var problem = Assert.Throws<DataNotBuiltException>(() => store.WhereIs(37.0, -113.0));

        Assert.Equal("not downloaded yet", problem.Message);
    }

    [Fact]
    public void The_borders_of_the_fixtures_know_utrecht()
    {
        var store = new JsonRegionStore(TestFiles.Fixture("regions.json"));

        var where = store.WhereIs(52.09, 5.12);

        Assert.Equal(("Netherlands", "Utrecht", "province"), (where.Country, where.Region, where.RegionType));
        Assert.Empty(store.LandscapesAt(52.09, 5.12));                          // a file from before the landscapes
    }
}
