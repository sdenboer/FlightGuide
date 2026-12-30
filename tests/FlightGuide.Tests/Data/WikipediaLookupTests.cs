using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Guide;
using FlightGuide.Tests.Fakes;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Data;

/// <summary>The Wikipedia lookups, against a small made-up Wikipedia in a real database.</summary>
public sealed class WikipediaLookupTests : IDisposable
{
    private static readonly FlightReading InFlight = Sample(Start, track: 0.0, speedKnots: 100.0);
    private static readonly FlightReading OnRunway = InFlight with { SpeedKnots = 0, OnGround = true };

    private readonly TempData data = new();
    private readonly FakeSettings settings = new() { Filters = FilterTicks.Default() };

    public WikipediaLookupTests()
    {
        data.MakeWikipedia(
            (1, "Old Castle", Point(8, 0), "landmark", 40000),
            (2, "Some School", Point(8, 5), "edu", 3000),
            (3, "Untyped Place", Point(9, 0), "", 500),
            (4, "Behind Us", Point(14, 180), "landmark", 9000));
    }

    public void Dispose() => data.Dispose();

    private List<string> Names(FlightReading plane)
    {
        var search = new AreaLookup(data.Store, new FakeRegionStore(), settings);
        return search.FindWikipediaPlaces(plane, course: 0, settings.Current).Select(place => place.Name).Order().ToList();
    }

    [Fact]
    public void Ahead_in_flight_every_article_is_read_whatever_is_ticked()
    {
        Assert.Equal(["Old Castle", "Some School", "Untyped Place"], Names(InFlight));      // which of them are listed is up to the guide book
    }

    [Fact]
    public void Articles_about_a_whole_area_are_found_by_their_title_in_any_case()
    {
        data.MakeWikipedia((5, "Lagos State", Point(300, 0), "adm1st", 0), (6, "Lagos", Point(300, 0), "city", 900));
        data.ChangeWikipedia("UPDATE articles SET lang = 'en', kind = CASE pageid WHEN 5 THEN 'area' ELSE 'town' END WHERE pageid > 4");
        data.ChangeWikipedia("INSERT INTO articles (pageid, title, lat, lon, type, kind, lang) VALUES (7, 'Lagos State', 6, 3, 'adm1st', 'area', 'de')");

        Assert.Equal(["wiki:5"], data.Store.AreaArticles(numbers: [], titles: ["Lagos state", "Lagos"]).Select(article => article.Id));
    }

    [Fact]
    public void Articles_about_a_whole_area_are_found_by_their_wikidata_number()
    {
        data.MakeWikipedia((5, "Georgia (U.S. state)", Point(300, 0), "adm1st", 0), (6, "Tbilisi", Point(300, 0), "city", 900));
        data.ChangeWikipedia("UPDATE articles SET lang = 'en', kind = CASE pageid WHEN 5 THEN 'area' ELSE 'town' END, wikidata = 'Q1428' WHERE pageid > 4");

        Assert.Equal(["wiki:5"], data.Store.AreaArticles(numbers: ["Q1428"], titles: ["Georgia"]).Select(article => article.Id));
    }

    [Fact]
    public void Articles_about_a_landscape_are_an_area_or_a_sight_with_its_number()
    {
        data.MakeWikipedia(
            (5, "Kazakh Steppe", Point(300, 0), "landscape", 0), (6, "Himalayas", Point(300, 0), "mountain", 900),
            (7, "Some hill", Point(300, 0), "mountain", 0), (8, "Himalaya", Point(300, 0), "mountain", 900));
        data.ChangeWikipedia("""
            UPDATE articles SET wikidata = 'Q' || pageid, lang = CASE pageid WHEN 8 THEN 'de' ELSE 'en' END,
                kind = CASE pageid WHEN 5 THEN 'area' WHEN 7 THEN NULL ELSE 'sight' END WHERE pageid > 4
            """);

        Assert.Equal(["wiki:5", "wiki:6"], data.Store.LandscapeArticles(["Q5", "Q6", "Q7", "Q8"]).Select(article => article.Id).Order());
    }

    [Fact]
    public void Articles_are_found_by_wikidata_number_or_by_name()
    {
        data.AddWikidataTypes((2, "Q2", []));
        IReadOnlyList<ListedPlace> places = [new() { Name = "Old Castle" }, new() { Name = "The school on the map", Wikidata = "Q2" }, new() { Name = "Unknown" }];

        var found = data.Store.ArticlesOf(places, EarthMath.BoxAround([Start], 20));

        Assert.Equal(["Old Castle", "Some School"], found.Select(article => article.Name).Order());
        Assert.Empty(data.Store.ArticlesOf(places, EarthMath.BoxAround([Start], 1)));
    }

    [Fact]
    public void A_place_gets_its_type_kind_and_score()
    {
        var search = new AreaLookup(data.Store, new FakeRegionStore(), settings);

        var places = search.FindWikipediaPlaces(InFlight, course: 0, settings.Current);

        var castle = places.Single(place => place.Name == "Old Castle");
        Assert.Equal(("Wikipedia landmark", "sight", 40000.0, PlaceSource.Wikipedia), (castle.Type, castle.Kind, castle.Score, castle.Source));
        Assert.Equal("Wikipedia article", places.Single(place => place.Name == "Untyped Place").Type);
    }

    [Fact]
    public void Tours_town_and_tour_score_come_from_the_file()
    {
        data.ChangeWikipedia("UPDATE articles SET tours = 'history architecture', tour_score = 50000, ordinary_town = 1, lang = 'nl' WHERE pageid = 1");

        var castle = data.Store.WikipediaPlacesIn(EarthMath.BoxAround([Start], 20), null).Single(place => place.Name == "Old Castle");

        Assert.Equal(["history", "architecture"], castle.Tours!);
        Assert.Equal((50000.0, true, "nl"), (castle.TourScore, castle.OrdinaryTown, castle.Language));
    }

    [Fact]
    public void Scored_places_need_the_score_or_the_tour_score_and_never_zero()
    {
        data.ChangeWikipedia("UPDATE articles SET tour_score = 20000 WHERE pageid = 2; UPDATE articles SET score = 0 WHERE pageid = 3");
        var box = EarthMath.BoxAround([Start], 20);

        Assert.Equal(["Old Castle", "Some School"], data.Store.ScoredPlacesIn(box, 30_000, 5_000).Select(place => place.Name).Order());
        Assert.Equal(["Behind Us", "Old Castle", "Some School"], data.Store.ScoredPlacesIn(box, 0, 0).Select(place => place.Name).Order());
    }

    [Fact]
    public void Along_your_path_not_off_to_the_side()
    {
        data.MakeWikipedia((5, "Far Right", EarthMath.Project(Point(8, 0), 90, 6), "landmark", 50000));       // 6 nm right of your path

        Assert.DoesNotContain("Far Right", Names(InFlight));
    }

    [Fact]
    public void On_the_ground_all_around_you()
    {
        Assert.Empty(Names(OnRunway));                                           // everything is more than 5 nm away

        var nearTheCastle = OnRunway with { Latitude = Point(8, 0).Latitude };
        Assert.Equal(["Old Castle", "Some School", "Untyped Place"], Names(nearTheCastle));
    }
}
