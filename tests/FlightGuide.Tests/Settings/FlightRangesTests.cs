using System.Text.Json;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Tests.Settings;

public class FlightRangesTests
{
    [Fact]
    public void The_demo_flight_gives_exactly_the_old_defaults()
    {
        var ranges = FlightRanges.ForFlight(95, 1200);

        Assert.Equal(new FlightRanges(20, 2.7, 16, 300, TrackAheadNm: 3, TrackWidthNm: 0.8, CourseWidthNm: 1.6, PassedWidthNm: 0.8, ForgetNm: 30), ranges);
    }

    [Fact]
    public void The_default_settings_are_the_custom_ranges_of_their_four_numbers()
    {
        var defaults = new GuideSettings();

        Assert.Equal(defaults, defaults.WithRanges(defaults.CustomRanges));
    }

    [Fact]
    public void Fast_and_high_is_longer_and_wider_but_stops_at_the_caps()
    {
        var ranges = FlightRanges.ForFlight(450, 35000);

        Assert.Equal((60.0, 15.0, 60.0), (ranges.LookupAheadNm, ranges.AroundNm, ranges.CourseAheadNm));
    }

    [Fact]
    public void Slow_and_low_is_short_and_narrow_but_never_below_the_least()
    {
        var ranges = FlightRanges.ForFlight(0, 0);

        Assert.Equal((5.0, 2.0, 5.0), (ranges.LookupAheadNm, ranges.AroundNm, ranges.CourseAheadNm));
    }

    [Fact]
    public void Forward_distances_follow_the_speed_and_the_widths_follow_the_height()
    {
        var fastSameHeight = FlightRanges.ForFlight(190, 1200);
        var slowAndHigh = FlightRanges.ForFlight(95, 2400);

        Assert.Equal((40.0, 32.0, 2.7), (fastSameHeight.LookupAheadNm, fastSameHeight.CourseAheadNm, fastSameHeight.AroundNm));
        Assert.Equal((20.0, 16.0, 5.4), (slowAndHigh.LookupAheadNm, slowAndHigh.CourseAheadNm, slowAndHigh.AroundNm));
    }

    [Fact]
    public void Low_and_slow_is_what_reset_goes_back_to()
    {
        var reset = FlightRanges.LowAndSlow;

        Assert.Equal((21.1, 6.8, 16.8, 300), (reset.LookupAheadNm, reset.AroundNm, reset.CourseAheadNm, reset.CourseWindowSeconds));
    }

    [Fact]
    public void The_widths_follow_from_around_you_and_the_beam_in_front_from_the_course_length()
    {
        var ranges = FlightRanges.Custom(30, 5.4, 32, 300);

        Assert.Equal((1.6 * 2, 0.8 * 2, 0.8 * 2, 6.0, 45.0), (ranges.CourseWidthNm, ranges.TrackWidthNm, ranges.PassedWidthNm, ranges.TrackAheadNm, ranges.ForgetNm));
    }

    [Fact]
    public void A_range_only_moves_when_it_is_more_than_ten_percent_off()
    {
        var now = FlightRanges.Custom(20, 2.7, 16, 300);

        Assert.Equal(20, now.MovedTowards(FlightRanges.Custom(21.5, 2.7, 16, 300), 0.1).LookupAheadNm);
        Assert.Equal(23, now.MovedTowards(FlightRanges.Custom(23, 2.7, 16, 300), 0.1).LookupAheadNm);
        Assert.Equal(2.7, now.MovedTowards(FlightRanges.Custom(20, 2.9, 16, 300), 0.1).AroundNm);
    }

    [Fact]
    public void The_settings_with_ranges_in_use_take_all_of_them()
    {
        var ranges = FlightRanges.ForFlight(300, 8000);

        var effective = new GuideSettings().WithRanges(ranges);

        Assert.Equal(effective, effective.WithRanges(ranges));
    }

    [Fact]
    public void The_settings_file_has_the_mode_as_a_word_and_not_the_calculated_ranges()
    {
        var json = JsonSerializer.Serialize(new GuideSettings { RangeMode = RangeMode.Dynamic }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Contains("\"rangeMode\":\"Dynamic\"", json);
        Assert.DoesNotContain("customRanges", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(RangeMode.Dynamic, JsonSerializer.Deserialize<GuideSettings>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!.RangeMode);
    }

    [Fact]
    public void A_settings_file_from_before_has_no_mode_and_stays_custom()
    {
        var old = JsonSerializer.Deserialize<GuideSettings>("{\"aroundNm\": 4}", new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        Assert.Equal((RangeMode.Custom, 4.0), (old.RangeMode, old.AroundNm));
    }
}
