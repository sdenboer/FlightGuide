using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Guide;

namespace FlightGuide.Tests.Guide;

/// <summary>Over Terwolde, heading 247: the flight where the guide could not see Apeldoorn off the left side.</summary>
public class NearbyTownsTests
{
    private static readonly FlightReading OverTerwolde = new(52.2857, 6.0915, 2830, 2820, 247, 264, 81, false);

    private static readonly double DefaultRadiusNm = new GuideSettings().NearbyTownsNm;

    private static Place MapTown(string name, string type, double lat, double lon) =>
        new($"osm:{name}", name, type, PlaceSource.Map, NearbyTowns.TownsFilter, [new LatLon(lat, lon)], HasWikipediaArticle: true);

    private static readonly Place[] Towns =
    [
        MapTown("Apeldoorn", "place city", 52.2156457, 5.9639485),
        MapTown("Deventer", "place city", 52.2532272, 6.1584725),
        MapTown("Zutphen", "place town", 52.1396933, 6.194772),
        MapTown("Zwolle", "place city", 52.5089759, 6.0943765),
        MapTown("Amersfoort", "place city", 52.15, 5.3833),
    ];

    [Fact]
    public void Gives_the_closest_towns_at_every_clock_position_with_the_distance_to_their_edge()
    {
        var picked = NearbyTowns.Pick(OverTerwolde, Towns, new PlacesLeftOut([]), DefaultRadiusNm);

        Assert.Equal(["Deventer", "Apeldoorn", "Zutphen", "Zwolle"], picked.Select(town => town.Name));
        var apeldoorn = picked.Single(town => town.Name == "Apeldoorn");
        Assert.Equal(11, apeldoorn.Clock);
        Assert.Equal(apeldoorn.DistNm!.Value - NearbyTowns.CityReachNm, apeldoorn.EdgeNm!.Value, 1);
        Assert.Equal(8, picked.Single(town => town.Name == "Deventer").Clock);
        Assert.Equal(4, picked.Single(town => town.Name == "Zwolle").Clock);
    }

    [Fact]
    public void Leaves_out_hidden_towns_and_anything_that_is_not_a_town()
    {
        var village = MapTown("Terwolde", "place village", 52.2817, 6.0998);

        var picked = NearbyTowns.Pick(OverTerwolde, [.. Towns, village], new PlacesLeftOut([new HiddenPlace("deventer")]), DefaultRadiusNm);

        Assert.DoesNotContain(picked, town => town.Name is "Deventer" or "Terwolde");
    }

    [Fact]
    public void Looks_as_far_as_you_choose()
    {
        var picked = NearbyTowns.Pick(OverTerwolde, Towns, new PlacesLeftOut([]), radiusNm: 5);

        Assert.Equal(["Deventer"], picked.Select(town => town.Name));
    }

    [Theory]
    [InlineData("aepoldorn", "apeldoorn", true)]
    [InlineData("deventor", "deventer", true)]
    [InlineData("apeldoorn", "amersfoort", false)]
    public void Misheard_names_are_spelled_close(string heard, string name, bool isClose)
    {
        Assert.Equal(isClose, CloseSpelling.Mistakes(heard, name) is not null);
    }
}
