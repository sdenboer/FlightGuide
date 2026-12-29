using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Tests.Places;

public class PlacesLeftOutTests
{
    private static readonly PlacesLeftOut LeftOut = new([new HiddenPlace("St Mary's Church", 52.09, 5.12), new HiddenPlace("Vecht")]);

    [Theory]
    [InlineData("St Mary's Church", 52.09, 5.12, true)]
    [InlineData("St. Mary's church", 52.10, 5.13, true)]                    // the article's spot is a little different
    [InlineData("St Mary's Church", 51.44, 5.48, false)]                    // another church
    [InlineData("St John's Church", 52.09, 5.12, false)]
    [InlineData("Vecht", 40, -90, true)]                                    // hidden before places had a spot
    public void A_place_is_hidden_and_not_every_place_of_that_name(string name, double latitude, double longitude, bool isHidden)
    {
        Assert.Equal(isHidden, LeftOut.Contains(PlaceAt(name, new LatLon(latitude, longitude))));
        Assert.Equal(isHidden, LeftOut.Contains(new MapMarker(name, "church", "around", null, false, latitude, longitude)));
    }

    [Fact]
    public void A_river_stays_hidden_all_along_its_way()
    {
        var leftOut = new PlacesLeftOut([new HiddenPlace("Rhine", 51.8, 6.1)]);

        Assert.True(leftOut.Contains(PlaceAt("Rhine", new LatLon(50.3, 7.6), new LatLon(50.4, 7.5))));
    }

    private static Place PlaceAt(string name, params LatLon[] points) => new("n1", name, "church", PlaceSource.Map, null, points, HasWikipediaArticle: false);
}
