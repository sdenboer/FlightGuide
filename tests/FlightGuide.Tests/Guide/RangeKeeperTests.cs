using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.Guide;

namespace FlightGuide.Tests.Guide;

public class RangeKeeperTests
{
    private readonly RangeKeeper keeper = new();
    private double seconds;

    private void Fly(double knots, double feet, int forSeconds)
    {
        for (var i = 0; i < forSeconds; i++)
        {
            keeper.Record(new FlightReading(52, 5, 3000, feet, 0, 0, knots, OnGround: false), seconds++);
        }
    }

    [Fact]
    public void There_are_no_ranges_before_the_plane_has_been_in_the_air()
    {
        keeper.Record(new FlightReading(52, 5, 0, 0, 0, 0, 0, OnGround: true), 0);

        Assert.Null(keeper.InUse);
    }

    [Fact]
    public void Steady_flight_gives_the_ranges_of_that_speed_and_height()
    {
        Fly(120, 3000, 200);

        Assert.Equal(FlightRanges.ForFlight(120, 3000), keeper.InUse);
    }

    [Fact]
    public void A_short_dip_in_speed_changes_nothing()
    {
        Fly(120, 3000, 100);
        var before = keeper.InUse;

        Fly(90, 3000, 10);

        Assert.Equal(before, keeper.InUse);
    }

    [Fact]
    public void A_drift_of_a_few_percent_changes_nothing()
    {
        Fly(120, 3000, 100);
        var before = keeper.InUse;

        Fly(125, 3000, 200);

        Assert.Equal(before, keeper.InUse);
    }

    [Fact]
    public void A_climb_of_a_few_minutes_makes_the_ranges_wider()
    {
        Fly(120, 1200, 100);
        Assert.Equal(2.7, keeper.InUse!.AroundNm);

        Fly(120, 6000, 200);

        Assert.InRange(keeper.InUse.AroundNm, 12.2, 13.5);      // 13.5 is where it is heading; it stays within 10% of that
    }

    [Fact]
    public void Time_on_the_ground_does_not_count()
    {
        Fly(120, 3000, 100);
        var before = keeper.InUse;

        for (var i = 0; i < 300; i++)
        {
            keeper.Record(new FlightReading(52, 5, 0, 0, 0, 0, 5, OnGround: true), seconds++);
        }

        Assert.Equal(before, keeper.InUse);
    }

    [Fact]
    public void A_new_flight_starts_again()
    {
        Fly(120, 3000, 100);

        keeper.Forget();

        Assert.Null(keeper.InUse);
    }
}
