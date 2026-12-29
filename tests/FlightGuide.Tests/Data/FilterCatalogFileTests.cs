using FlightGuide.Core.Domain.Places;
using FlightGuide.Data;

namespace FlightGuide.Tests.Data;

public class FilterCatalogFileTests
{
    private const string UntypedArticles = "w_other";

    [Fact]
    public void No_preset_tour_brings_up_articles_without_a_type()
    {
        var tours = FilterCatalogFile.Load().Tours;

        Assert.NotEmpty(tours);
        Assert.All(tours, tour => Assert.DoesNotContain(UntypedArticles, tour.WikipediaFilters));
    }

    [Fact]
    public void There_are_seven_tours_with_the_kinds_of_places_that_fit_them()
    {
        var tours = FilterCatalogFile.Load().Tours.ToDictionary(tour => tour.Id, tour => string.Join(" ", tour.Tags ?? []));

        Assert.Equal(["sightseeing", "history", "military", "nature", "engineering", "culture", "curiosities"], FilterCatalogFile.Load().Tours.Select(tour => tour.Id));
        Assert.Equal(["", "history", "military", "nature", "engineering", "culture architecture", "curiosities"], tours.Values);
        Assert.Subset(
            FameFile.Load().TourKinds.Select(kind => kind.Name).Append(PlaceKind.CuriositiesTag).ToHashSet(),
            tours.Values.SelectMany(tags => tags.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToHashSet());
    }

    [Fact]
    public void Landmarks_buildings_events_and_untyped_articles_are_broad()
    {
        var broad = FilterCatalogFile.Load().WikipediaFilters.Where(filter => filter.Broad).Select(filter => filter.Id).Order();

        Assert.Equal(["w_building", "w_event", "w_landmark", "w_other"], broad);
    }

    [Fact]
    public void There_are_filters_by_wikidata_type()
    {
        Assert.Contains(FilterCatalogFile.Load().WikipediaFilters, filter => filter.ByWikidataType);
    }

    [Fact]
    public void Every_wikidata_type_in_the_catalog_is_a_wikidata_number()
    {
        Assert.All(FilterCatalogFile.Load().WikidataTypesInUse, type => Assert.Matches("^Q[0-9]+$", type));
    }

    [Fact]
    public void Every_filter_a_tour_names_exists_in_the_catalog()
    {
        var catalog = FilterCatalogFile.Load();
        var known = catalog.MapFilters.Select(filter => filter.Id).Concat(catalog.WikipediaFilters.Select(filter => filter.Id)).ToHashSet();

        Assert.All(catalog.Tours.SelectMany(tour => tour.MapFilters.Concat(tour.WikipediaFilters)), id => Assert.Contains(id, known));
    }
}
