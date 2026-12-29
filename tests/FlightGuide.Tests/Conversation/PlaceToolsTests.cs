using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Conversation;

/// <summary>The guide's look and find tools, with a small made-up map and Wikipedia around a plane heading north.</summary>
public sealed class PlaceToolsTests : IDisposable
{
    private static readonly LatLon Here = new(52.0, 5.0);

    private static readonly FlightNotes InFlight = new() { Status = "ok", Updated = "12:00:00", Lat = 52.0, Lon = 5.0, Heading = 0 };

    private readonly TempData data = new();

    public PlaceToolsTests()
    {
        var lake = new[] { 0, 90, 180, 270 }.Select(bearing => Spot(0.3, bearing)).ToList();
        lake.Add(lake[0]);
        data.MakeMap(
            ("road", "Waterlinieweg", "highway primary", [Spot(0.2, 270), Spot(0.2, 90)], null),      // roads are off by default
            ("lake", "Big Pond", "natural water", [.. lake], null),                                   // we're right above it
            ("mill", "De Ster", "man made windmill", [Spot(2, 90)], """{"wiki": 1}"""),               // 3 o'clock, 2 nm
            ("town", "Faraway", "place town", [Spot(15, 0)], null));
        data.MakeWikipedia((1, "Dom Tower", Spot(2.1, 90), "landmark", 60000), (2, "De Ster", Spot(2, 90), "landmark", 9000));
    }

    private LookAndFind Tools => new(data.Store, new FakeSettings());

    public void Dispose() => data.Dispose();

    private static LatLon Spot(double nm, double bearing) => EarthMath.Project(Here, bearing, nm);

    [Fact]
    public void Below_finds_the_road_even_with_its_filter_off()
    {
        var answer = Tools.Look(InFlight, clock: null, distanceNm: null);

        Assert.Equal(["Big Pond", "Waterlinieweg"], answer.Places.Select(place => place.Name).Take(2));
        Assert.True(answer.Places[0].Below);
    }

    [Fact]
    public void At_a_clock_position()
    {
        var answer = Tools.Look(InFlight, clock: 3, distanceNm: 2);

        Assert.Equal(["De Ster", "Dom Tower"], answer.Places.Select(place => place.Name));         // the mill once, not twice
        Assert.Equal((3, 2.0, true), (answer.Places[0].Clock, answer.Places[0].DistNm, answer.Places[0].Wikipedia));
        Assert.Equal("Wikipedia landmark", answer.Places[1].Type);
    }

    [Fact]
    public void Nothing_there_says_so()
    {
        var answer = Tools.Look(InFlight, clock: 6, distanceNm: 10);

        Assert.Empty(answer.Places);
        Assert.Equal("Nothing with a name within 4.0 nm of that spot.", answer.Nothing);
    }

    [Fact]
    public void Find_by_name()
    {
        Assert.Equal([new ToolPlace("Faraway", "place town", 15.0, 12, "ahead", null, null)], Tools.Find(InFlight, "faraway").Places);
        Assert.Contains("Nothing called", Tools.Find(InFlight, "Atlantis").Nothing);
    }

    [Fact]
    public void Find_puts_the_best_match_first()
    {
        data.MakeWikipedia((3, "Domus Medica", Spot(1, 270), "landmark", 100), (4, "Dom", Spot(3, 0), "landmark", 9000));

        Assert.Equal("Dom", Tools.Find(InFlight, "dom").Places[0].Name);              // the exact name, though further away
    }

    [Fact]
    public void Says_so_when_the_sim_is_not_running()
    {
        var notRunning = FlightNotes.WithoutFlight("sim not running", "12:00:00");

        var problem = Assert.Throws<InvalidOperationException>(() => Tools.Look(notRunning, null, null));

        Assert.Contains("sim not running", problem.Message);
    }
}
