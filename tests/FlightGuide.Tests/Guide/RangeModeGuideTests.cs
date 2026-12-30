using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>A barn 4 nm to the side of the track: it is "around you" only when the ranges are wide enough.</summary>
public class RangeModeGuideTests
{
    private readonly TestGuide test = new();

    public RangeModeGuideTests() => test.Places.Add(MapPlace("a", "Far Barn", "historic mine", Point(4, 90)));

    private static FlightReading Flying(double heightFeet) =>
        new(Start.Latitude, Start.Longitude, 5000 + heightFeet, heightFeet, 0, 0, 120, OnGround: false);

    private IEnumerable<string> AroundAfterFlyingAt(double heightFeet)
    {
        test.Fly(Flying(heightFeet));
        return test.Names(test.Guide.CurrentGuideBook().Around);
    }

    private MapRanges? RangesAfterFlying()
    {
        test.Guide.Update(Flying(1000));
        test.Guide.CurrentGuideBook();
        return test.Guide.CurrentMap().Ranges;
    }

    private static MapRanges OnTheMap(FlightRanges ranges) =>
        new(ranges.AroundNm, ranges.TrackAheadNm, ranges.TrackWidthNm, ranges.CourseAheadNm, ranges.CourseWidthNm);

    [Fact]
    public void Custom_uses_the_numbers_you_set()
    {
        test.Settings.Current = new GuideSettings { RangeMode = RangeMode.Custom, AroundNm = 6 };

        Assert.Contains("Far Barn", AroundAfterFlyingAt(1000));
    }

    [Fact]
    public void Custom_with_the_default_numbers_does_not_reach_that_far()
    {
        test.Settings.Current = new GuideSettings { RangeMode = RangeMode.Custom };

        Assert.DoesNotContain("Far Barn", AroundAfterFlyingAt(1000));
    }

    [Fact]
    public void Dynamic_low_down_looks_only_a_short_way_to_the_sides()
    {
        test.Settings.Current = new GuideSettings { RangeMode = RangeMode.Dynamic };

        Assert.DoesNotContain("Far Barn", AroundAfterFlyingAt(1000));
    }

    [Fact]
    public void Dynamic_higher_up_looks_further_to_the_sides()
    {
        test.Settings.Current = new GuideSettings { RangeMode = RangeMode.Dynamic };

        Assert.Contains("Far Barn", AroundAfterFlyingAt(3000));
    }

    [Fact]
    public void Dynamic_ignores_the_custom_numbers()
    {
        test.Settings.Current = new GuideSettings { RangeMode = RangeMode.Dynamic, AroundNm = 15 };

        Assert.DoesNotContain("Far Barn", AroundAfterFlyingAt(1000));
    }

    [Fact]
    public void The_map_shows_the_ranges_in_use()
    {
        test.Settings.Current = new GuideSettings { RangeMode = RangeMode.Dynamic };

        Assert.Equal(OnTheMap(FlightRanges.ForFlight(120, 1000)), RangesAfterFlying());
    }

    [Fact]
    public void The_map_shows_the_custom_ranges()
    {
        test.Settings.Current = new GuideSettings { RangeMode = RangeMode.Custom, CourseAheadNm = 33 };

        Assert.Equal(OnTheMap(test.Settings.Current.CustomRanges), RangesAfterFlying());
    }
}
