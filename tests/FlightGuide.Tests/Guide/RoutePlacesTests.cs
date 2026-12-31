using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Tests.Fakes;
using FlightGuide.Web.Pages;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>"Along GPS route": the best places of every section of the flight plan, 200 nm to the north in five sections of 40 nm.</summary>
public class RoutePlacesTests
{
    private readonly TestGuide test = new();

    public RoutePlacesTests()
    {
        AtFame("national");
        test.Settings.Current = test.Settings.Current with { RoutePlacesPerSection = 1 };
    }

    private void AtFame(string step) => test.Settings.Filters = TempData.Catalog.Resolve(SavedFilterChoices.Nothing with { Fame = step });

    /// <summary>A sight this far along the route, and this far beside it.</summary>
    private void Sight(string name, double alongNm, double score, double besideNm = 1) =>
        test.Places.Add(WikipediaPlace(name, name, "Wikipedia landmark", EarthMath.Project(Point(alongNm, 0), 90, besideNm), score, broad: true));

    private IEnumerable<string> AlongRoute(double flownNm = 0, int next = 1)
    {
        test.Guide.Update(Sample(Point(0, 0), track: 0));
        test.Guide.SetFlightPlan([Start, Point(200, 0)], next);
        test.LookAround();
        test.Guide.Update(Sample(Point(Math.Min(flownNm, 9), 0), track: 0));
        for (var nm = 9.0; nm < flownNm; nm += 9)
        {
            test.Guide.Update(Sample(Point(Math.Min(nm + 9, flownNm), 0), track: 0));          // a bigger jump is a new flight
        }

        test.Guide.CurrentGuideBook();
        return test.Guide.CurrentMap().AlongRoute.Select(sight => sight.Name);
    }

    [Fact]
    public void Every_section_shows_its_best_so_a_city_does_not_take_the_whole_list()
    {
        Sight("Tower", 100, 4_000_000);
        Sight("Museum", 101, 1_500_000);
        Sight("Castle", 190, 40_000);
        Sight("Mill", 50, 35_000);

        Assert.Equal(["Mill", "Tower", "Castle"], AlongRoute());
    }

    [Fact]
    public void You_choose_how_many_each_section_shows()
    {
        test.Settings.Current = test.Settings.Current with { RoutePlacesPerSection = 2 };
        Sight("Tower", 100, 4_000_000);
        Sight("Museum", 101, 1_500_000);
        Sight("Church", 102, 1_000_000);

        Assert.Equal(["Tower", "Museum"], AlongRoute());
    }

    [Fact]
    public void What_is_outside_the_corridor_is_left_out()
    {
        Sight("Near", 100, 40_000, besideNm: 4.9);
        Sight("Far", 60, 4_000_000, besideNm: 5.1);

        Assert.Equal(["Near"], AlongRoute());
    }

    [Fact]
    public void Even_with_everything_a_place_must_be_known_in_its_own_region()
    {
        AtFame("everything");
        Sight("Known", 100, 6_000);
        Sight("Unknown", 60, 4_000);

        Assert.Equal(["Known"], AlongRoute());
    }

    [Fact]
    public void What_you_have_passed_goes_off_the_list_and_nothing_takes_its_place()
    {
        Sight("Passed", 90, 4_000_000);
        Sight("Second best", 115, 1_500_000);
        Sight("Castle", 190, 40_000);

        Assert.Equal(["Castle"], AlongRoute(flownNm: 100));
    }

    [Fact]
    public void It_is_not_in_the_recommendations_too_but_the_guide_still_knows_it()
    {
        Sight("Tower", 30, 4_000_000);
        Sight("Off route", 30, 1_000_000, besideNm: 15);

        Assert.Equal(["Tower"], AlongRoute());
        Assert.Equal(["Off route"], test.Guide.CurrentMap().Recommendations.Select(sight => sight.Name));
        Assert.Contains("Tower", test.Names(test.Guide.CurrentGuideBook().Recommendations));
    }

    [Fact]
    public void A_place_around_you_is_only_in_that_list()
    {
        Sight("Close", 1, 4_000_000);

        Assert.Empty(AlongRoute());
        Assert.Contains("Close", test.Guide.CurrentMap().Places.Select(marker => marker.Name));
    }

    [Fact]
    public void The_group_is_the_last_one_and_is_gone_without_a_flight_plan()
    {
        Sight("Castle", 190, 40_000);
        AlongRoute();

        var group = PlaceGroups.Of(test.Guide.CurrentGuideBook(), test.Guide.CurrentMap())[^1];
        Assert.Equal(("Along GPS route", "along_route|Castle"), (group.Title, group.Places.Single().Key));

        test.Guide.SetFlightPlan([], next: null);
        test.Guide.CurrentGuideBook();
        Assert.Empty(test.Guide.CurrentMap().AlongRoute);
    }

    [Fact]
    public void A_wider_corridor_works_straight_away()
    {
        Sight("Near", 100, 40_000);
        Sight("Wide", 180, 40_000, besideNm: 9);
        Assert.Equal(["Near"], AlongRoute());

        test.Settings.Current = test.Settings.Current with { RouteCorridorNm = 10 };

        Assert.Equal(["Near", "Wide"], AlongRoute());
    }

    [Fact]
    public void The_settings_stay_within_limits()
    {
        var editor = new SettingsEditor(test.Settings, new FakeSecretStore(), FakeModelCatalog.NoChoices);

        editor.Save(now => now with { RouteCorridorNm = 0, RouteSections = 99, RoutePlacesPerSection = 0 });

        var saved = test.Settings.Current;
        Assert.Equal((1.0, 20, 1), (saved.RouteCorridorNm, saved.RouteSections, saved.RoutePlacesPerSection));
    }
}
