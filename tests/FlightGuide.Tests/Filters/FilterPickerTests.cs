using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Services.Filters;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Filters;

public class FilterPickerTests
{
    private static readonly FilterCatalog Catalog = TempData.Catalog;

    private readonly FakeActiveFiltersStore store = new();
    private readonly ListLogWriter logLines = new();
    private readonly FilterPicker picker;

    public FilterPickerTests()
    {
        var log = new ActivityLog(new FakeClock(), logLines);
        picker = new FilterPicker(Catalog, store, log, new SelectedFilters(Catalog, store));
    }

    [Fact]
    public void Nothing_picked_means_the_first_tour_and_the_default_step()
    {
        var listing = picker.Listing();

        Assert.Equal(Catalog.DefaultTour, listing.Tour);
        Assert.Equal(Catalog.DefaultFame, listing.Fame);
        Assert.Equal(Catalog.Tours.Select(tour => tour.Id), listing.Tours.Select(tour => tour.Id));
    }

    [Fact]
    public void Every_tour_lists_the_filters_it_ticks_also_defaults_and_scratch()
    {
        var ticks = picker.Listing().Ticks;

        Assert.Empty(ticks["scratch"]);
        Assert.Contains("peaks", ticks["defaults"]);
        Assert.All(Catalog.Tours, tour => Assert.Equal(tour.MapFilters.Concat(tour.WikipediaFilters).Order(), ticks[tour.Id].Order()));
    }

    [Fact]
    public void Picking_a_tour_and_logging_it()
    {
        picker.PickTour("nature");

        Assert.Equal("nature", picker.Listing().Tour);
        Assert.Contains("Tour: Nature", logLines.Lines.Single());
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("defaults")]
    [InlineData("scratch")]
    [InlineData("my:nobody")]
    public void A_tour_that_cannot_be_picked_changes_nothing(string tourId)
    {
        picker.PickTour("nature");

        picker.PickTour(tourId);

        Assert.Equal("nature", picker.Listing().Tour);
    }

    [Fact]
    public void A_tour_of_your_own_is_made_ticked_and_picked()
    {
        var listing = picker.SaveTour("  My   Alps ", new Dictionary<string, bool> { ["peaks"] = true }, " glaciers  and passes ", oldName: null);

        Assert.Equal("my:My Alps", listing.Tour);
        Assert.Equal(new ListedTour("my:My Alps", "My Alps", "glaciers and passes", Mine: true), listing.Tours.Last());
        Assert.Equal(["peaks"], listing.Ticks["my:My Alps"]);
    }

    [Theory]
    [InlineData("", "Give your tour a name.")]
    [InlineData("   ", "Give your tour a name.")]
    [InlineData("nature", "There is already a tour called nature.")]
    [InlineData("SIGHTSEEING", "There is already a tour called SIGHTSEEING.")]
    public void A_tour_needs_its_own_name(string name, string problem)
    {
        var listing = picker.SaveTour(name, new Dictionary<string, bool>(), "", oldName: null);

        Assert.Equal(problem, listing.Problem);
        Assert.Empty(store.Saved.MyTours);
    }

    [Fact]
    public void A_name_of_your_own_tour_is_taken_unless_you_are_changing_that_tour()
    {
        picker.SaveTour("Mine", new Dictionary<string, bool>(), "", oldName: null);

        Assert.Equal("There is already a tour called mine.", picker.SaveTour("mine", new Dictionary<string, bool>(), "", oldName: null).Problem);
        var renamed = picker.SaveTour("Mine too", new Dictionary<string, bool>(), "", oldName: "Mine");

        Assert.Null(renamed.Problem);
        Assert.Equal(["Mine too"], store.Saved.MyTours.Keys);
    }

    [Fact]
    public void Deleting_the_picked_tour_goes_back_to_the_first()
    {
        picker.SaveTour("Mine", new Dictionary<string, bool>(), "", oldName: null);

        var listing = picker.DeleteTour("Mine");

        Assert.Equal(Catalog.DefaultTour, listing.Tour);
        Assert.Empty(store.Saved.MyTours);
    }

    [Fact]
    public void Deleting_another_tour_keeps_the_pick()
    {
        picker.SaveTour("Mine", new Dictionary<string, bool>(), "", oldName: null);
        picker.PickTour("nature");

        picker.DeleteTour("Mine");

        Assert.Equal("nature", picker.Listing().Tour);
    }

    [Fact]
    public void The_fame_step()
    {
        picker.SetFame("famous");
        picker.SetFame("nonsense");

        Assert.Equal(("famous", "famous"), (picker.Fame, picker.Listing().Fame));
    }

    [Fact]
    public void Your_choices_reach_the_guide_straight_away()
    {
        var choices = new SelectedFilters(Catalog, store);

        picker.PickTour("nature");
        picker.SetFame("everything");

        Assert.StartsWith("Nature", choices.Current.TourFocus);
        Assert.Equal(new FameThreshold(0, 0, MapWithoutArticle: true), choices.Current.Fame);
    }

    [Fact]
    public void Your_extra_focus_adds_to_the_tour_focus_and_keeps_through_a_change_of_tour()
    {
        var choices = new SelectedFilters(Catalog, store);

        picker.PickTour("nature");
        picker.SetExtraFocus("  castles   and ww2 ");

        Assert.StartsWith("Nature", choices.Current.TourFocus);
        Assert.EndsWith("Also focus on: castles and ww2", choices.Current.TourFocus);
        Assert.Equal("castles and ww2", picker.Listing().ExtraFocus);

        picker.PickTour("history");
        Assert.StartsWith("History", choices.Current.TourFocus);
        Assert.EndsWith("Also focus on: castles and ww2", choices.Current.TourFocus);
    }

    [Fact]
    public void An_empty_extra_focus_leaves_the_tour_focus_as_it_was()
    {
        var choices = new SelectedFilters(Catalog, store);
        picker.PickTour("nature");
        var before = choices.Current.TourFocus;

        picker.SetExtraFocus("castles");
        picker.SetExtraFocus("   ");

        Assert.Equal(before, choices.Current.TourFocus);
        Assert.Equal("", picker.Listing().ExtraFocus);
    }
}
