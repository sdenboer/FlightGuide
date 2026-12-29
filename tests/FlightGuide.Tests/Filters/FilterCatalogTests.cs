using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.Guide;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Filters;

public sealed class FilterCatalogTests : IDisposable
{
    private static readonly FilterCatalog Catalog = TempData.Catalog;

    private readonly TempData data = new();

    public void Dispose() => data.Dispose();

    [Fact]
    public void Defaults_switch_some_filters_on_and_others_off()
    {
        var choice = FilterTicks.Default();

        Assert.True(choice.IsOn("peaks"));
        Assert.False(choice.IsOn("localities"));
    }

    [Fact]
    public void The_map_holds_every_filter_with_openstreetmap_tags_as_they_are()
    {
        Assert.Equal("peaks", Catalog.MapFilterOf("natural peak", ""));
        Assert.Equal("localities", Catalog.MapFilterOf("place locality", ""));       // off by default, but in the map
        Assert.DoesNotContain("localities", FilterTicks.Default().SwitchedOn);
    }

    [Fact]
    public void Wikipedia_types_as_they_are()
    {
        Assert.Equal("w_landmark", Catalog.WikipediaFilterOf("landmark"));
        Assert.Equal("w_other", Catalog.WikipediaFilterOf("something new"));
        Assert.Equal("w_other", Catalog.WikipediaFilterOf(""));
    }

    [Fact]
    public void Every_tour_uses_real_filters_and_keeps_villages_but_not_hamlets()
    {
        var everyFilter = Catalog.Defaults().Keys.ToHashSet();

        foreach (var tour in Catalog.Tours)
        {
            Assert.Subset(everyFilter, tour.MapFilters.Concat(tour.WikipediaFilters).ToHashSet());
            Assert.Contains("villages", tour.MapFilters);
            Assert.DoesNotContain("hamlets", tour.MapFilters);
        }
    }

    [Fact]
    public void A_tour_ticks_exactly_its_filters()
    {
        var choice = Catalog.Resolve(SavedFilterChoices.Nothing with { Tour = "nature" });

        Assert.True(choice.IsOn("peaks") && choice.IsOn("w_landscape"));
        Assert.False(choice.IsOn("castles") || choice.IsOn("w_landmark") || choice.IsOn("hamlets"));
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("my:nobody")]
    [InlineData("defaults")]
    [InlineData("scratch")]
    [InlineData("sports")]                                  // a tour of the time there were thirteen
    [InlineData("politics")]
    public void An_unknown_tour_means_the_first_tour(string picked)
    {
        var choice = Catalog.Resolve(SavedFilterChoices.Nothing with { Tour = picked, Fame = "nonsense" });

        Assert.Equal("Sightseeing: the best-known things to see", choice.TourFocus);
        Assert.Equal(new FameThreshold(30_000, 5_000, MapWithoutArticle: false), choice.Fame);            // national
    }

    [Fact]
    public void A_tour_of_your_own_with_and_without_a_focus()
    {
        var mine = new Dictionary<string, CustomTour>
        {
            ["My Alps"] = new("glaciers and passes", new Dictionary<string, bool> { ["peaks"] = true }),
            ["Alps"] = new("", new Dictionary<string, bool>()),
        };

        Assert.Equal("My Alps: glaciers and passes", Catalog.Resolve(new SavedFilterChoices("my:My Alps", null, mine)).TourFocus);
        Assert.Equal("Alps", Catalog.Resolve(new SavedFilterChoices("my:Alps", null, mine)).TourFocus);
    }

    [Fact]
    public void Hamlets_have_their_own_tick()
    {
        data.MakeMap(
            ("h", "Some Hamlet", "place hamlet", [TestGuide.Point(10, 0)], null),
            ("v", "Some Village", "place village", [TestGuide.Point(10, 2)], null));
        var plane = TestGuide.Sample(TestGuide.Start, track: 0.0, speedKnots: 100.0);
        var settings = new Fakes.FakeSettings { Filters = FilterTicks.Default() };

        List<Place> Found() => new AreaLookup(data.Store, new Fakes.FakeRegionStore(), settings).FindOnMap(plane, 0, settings.Current, new HashSet<string>()).Places.ToList();

        Assert.Equal(["Some Village"], Found().Select(place => place.Name));                    // hamlets are off by default
        settings.Filters = FilterTicks.Default(("hamlets", true));
        Assert.Equal(["Some Hamlet", "Some Village"], Found().Select(place => place.Name).Order());
        Assert.Equal(["hamlets", "villages"], Found().Select(place => place.Filter!).Order());
    }
}
