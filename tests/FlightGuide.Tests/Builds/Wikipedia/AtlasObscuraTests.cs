using System.Globalization;
using System.Net;
using FlightGuide.Builds;
using FlightGuide.Builds.Wikipedia;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Tests.Fakes;
using Microsoft.Data.Sqlite;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Builds.Wikipedia;

/// <summary>
/// Which places are on Atlas Obscura, the guide to curious places: Wikidata knows each place's page (property P7772), the
/// build stores them in wiki.sqlite, and the store hands them over as ordinary places with a flag and a link.
/// </summary>
public sealed class AtlasObscuraTests : IDisposable
{
    private const string Entity = "http://www.wikidata.org/entity/";
    private readonly TempData data = new();

    public void Dispose() => data.Dispose();

    /// <summary>One answer row: the item, its page name, and optionally a position and names.</summary>
    private static string Row(string item, string slug, string? point = null, string? english = null, string? other = null)
    {
        var fields = new List<string> { Field("item", Entity + item), Field("slug", slug) };
        if (point is not null)
        {
            fields.Add(Field("where", point));
        }

        if (english is not null)
        {
            fields.Add(Field("en", english));
        }

        if (other is not null)
        {
            fields.Add(Field("any", other));
        }

        return "{" + string.Join(",", fields) + "}";
    }

    /// <summary>A position as Wikidata writes it: longitude first.</summary>
    private static string Wkt(LatLon spot) => string.Create(CultureInfo.InvariantCulture, $"Point({spot.Longitude} {spot.Latitude})");

    private static string Field(string name, string value) => $"\"{name}\":{{\"value\":\"{value}\"}}";

    private static HttpResponseMessage Answer(IEnumerable<string> rows) =>
        new(HttpStatusCode.OK) { Content = new StringContent("{\"results\":{\"bindings\":[" + string.Join(",", rows) + "]}}") };

    private static AtlasObscuraQuery Asking(FakeHttpHandler handler) =>
        new(new WikidataClient(new HttpClient(handler), (_, _) => Task.CompletedTask), _ => { });

    /// <summary>The Grasberg mine (no article in our Wikipedia), Old Castle (article 1), and an item without a position.</summary>
    private static FakeHttpHandler ThreeItems() => new((_, _) => Answer(
    [
        Row("Q119297", "grasberg-mine", "Point(137.1167 -4.0583)", english: "Grasberg mine"),
        Row("Q10", "old-castle", "Point(5.0 52.0)", english: "Old Castle"),
        Row("Q5", "somewhere-unknown"),
    ]));

    private static List<(string Qid, string Slug, double Lat, double Lon, string Label)> StoredIn(string path)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT qid, slug, lat, lon, label FROM atlas_obscura ORDER BY qid";
        using var rows = command.ExecuteReader();
        var found = new List<(string, string, double, double, string)>();
        while (rows.Read())
        {
            found.Add((rows.GetString(0), rows.GetString(1), rows.GetDouble(2), rows.GetDouble(3), rows.GetString(4)));
        }

        return found;
    }

    /// <summary>A Wikipedia file with Old Castle (Q10) and a school, then the Atlas Obscura places put in by the update.</summary>
    private async Task<List<string>> WikipediaWithAtlasObscuraAsync(FakeHttpHandler wikidata)
    {
        data.MakeWikipedia((1, "Old Castle", Point(8, 0), "landmark", 40000), (2, "Some School", Point(8, 5), "edu", 3000));
        data.AddWikidataTypes((1, "Q10", []), (2, "Q20", []));
        var said = new List<string>();
        await new AtlasObscuraUpdate(Asking(wikidata), data.WikipediaPath, said.Add).RunAsync(CancellationToken.None);
        return said;
    }

    [Fact]
    public async Task Every_item_with_a_position_is_kept_and_the_others_are_only_counted()
    {
        var found = await Asking(ThreeItems()).PlacesAsync(CancellationToken.None);

        Assert.Equal(["Q119297", "Q10"], found.Places.Select(place => place.Wikidata));
        Assert.Equal(3, found.ItemsFound);
        Assert.True(found.Complete);
        var mine = found.Places[0];
        Assert.Equal(("grasberg-mine", -4.0583, 137.1167, "Grasberg mine"), (mine.Slug, mine.Lat, mine.Lon, mine.Label));
    }

    [Fact]
    public async Task A_place_without_an_english_name_gets_one_in_another_language_or_else_its_page_name()
    {
        var handler = new FakeHttpHandler((_, _) => Answer(
        [
            Row("Q1", "kasteel-de-haar", "Point(5.0 52.1)", other: "Kasteel de Haar"),
            Row("Q2", "nameless-spring", "Point(6.0 51.0)"),
        ]));

        var found = await Asking(handler).PlacesAsync(CancellationToken.None);

        Assert.Equal(["Kasteel de Haar", "nameless spring"], found.Places.Select(place => place.Label));
    }

    [Fact]
    public async Task A_long_list_comes_in_pages_until_a_page_is_not_full()
    {
        var handler = new FakeHttpHandler((_, body) => Answer(Uri.UnescapeDataString(body).Contains("OFFSET 0", StringComparison.Ordinal)
            ? Enumerable.Range(1, AtlasObscuraQuery.PageSize).Select(number => Row($"Q{number}", $"place-{number}", "Point(1 2)"))
            : [Row("Q999999", "the-last-one", "Point(3 4)")]));

        var found = await Asking(handler).PlacesAsync(CancellationToken.None);

        Assert.Equal(2, handler.Bodies.Count);
        Assert.Contains($"OFFSET {AtlasObscuraQuery.PageSize}", Uri.UnescapeDataString(handler.Bodies[1]));
        Assert.Equal(AtlasObscuraQuery.PageSize + 1, found.Places.Count);
    }

    [Fact]
    public async Task The_question_asks_for_the_atlas_obscura_page_the_position_and_the_name()
    {
        var handler = new FakeHttpHandler((_, _) => Answer([]));

        await Asking(handler).PlacesAsync(CancellationToken.None);

        var question = Uri.UnescapeDataString(handler.Bodies.Single());
        Assert.Contains("wdt:P7772", question);
        Assert.Contains("wdt:P625", question);
        Assert.Contains("rdfs:label", question);
    }

    [Fact]
    public async Task When_wikidata_keeps_failing_the_list_is_not_complete()
    {
        var handler = new FakeHttpHandler((_, _) => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var found = await Asking(handler).PlacesAsync(CancellationToken.None);

        Assert.False(found.Complete);
        Assert.Empty(found.Places);
    }

    [Theory]
    [InlineData("Point(137.1167 -4.0583)", -4.0583, 137.1167)]
    [InlineData("Point(-0.5 51.25)", 51.25, -0.5)]
    [InlineData("POINT(137.115833 -4.052778)", -4.052778, 137.115833)]
    public void A_position_on_earth_is_read_as_longitude_then_latitude(string point, double lat, double lon)
    {
        Assert.Equal((lat, lon), AtlasObscuraQuery.PositionOf(point));
    }

    [Theory]
    [InlineData("<http://www.wikidata.org/entity/Q405> Point(23.47 0.67)")]
    [InlineData("not a point")]
    [InlineData(null)]
    public void A_point_on_another_globe_or_no_point_is_no_position(string? point)
    {
        Assert.Null(AtlasObscuraQuery.PositionOf(point));
    }

    [Fact]
    public async Task The_update_stores_the_places_that_match_an_article_by_wikidata_number()
    {
        var said = await WikipediaWithAtlasObscuraAsync(ThreeItems());

        Assert.Equal([("Q10", "old-castle", 52.0, 5.0, "Old Castle")], StoredIn(data.WikipediaPath));
        Assert.Contains(said, line => line.Contains("1 are a Wikipedia place and got the flag", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_update_that_did_not_get_the_whole_list_keeps_what_was_stored()
    {
        await WikipediaWithAtlasObscuraAsync(ThreeItems());
        var down = new FakeHttpHandler((_, _) => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        await new AtlasObscuraUpdate(Asking(down), data.WikipediaPath, _ => { }).RunAsync(CancellationToken.None);

        Assert.Single(StoredIn(data.WikipediaPath));
    }

    [Fact]
    public async Task The_store_flags_an_article_on_atlas_obscura_and_links_to_its_page()
    {
        await WikipediaWithAtlasObscuraAsync(ThreeItems());

        var places = data.Store.WikipediaPlacesIn(EarthMath.BoxAround([Start], 20), ticked: null);

        var castle = places.Single(place => place.Name == "Old Castle");
        Assert.True(castle.OnAtlasObscura);
        Assert.Equal("https://www.atlasobscura.com/places/old-castle", castle.AtlasObscuraLink);
        var school = places.Single(place => place.Name == "Some School");
        Assert.False(school.OnAtlasObscura);
        Assert.Null(school.AtlasObscuraLink);
    }

    [Fact]
    public async Task An_atlas_obscura_place_without_an_article_is_not_stored_and_adds_no_place()
    {
        await WikipediaWithAtlasObscuraAsync(new FakeHttpHandler((_, _) => Answer([Row("Q119297", "grasberg-mine", Wkt(Point(9, 0)), english: "Grasberg mine")])));

        var places = data.Store.WikipediaPlacesIn(EarthMath.BoxAround([Start], 20), ticked: null);

        Assert.Empty(StoredIn(data.WikipediaPath));
        Assert.Equal(["Old Castle", "Some School"], places.Select(place => place.Name).Order());
    }

    [Fact]
    public void An_article_without_an_atlas_obscura_page_is_not_marked()
    {
        data.MakeWikipedia((1, "Old Castle", Point(8, 0), "landmark", 40000));

        var castle = data.Store.WikipediaPlacesIn(EarthMath.BoxAround([Start], 20), ticked: null).Single();

        Assert.False(castle.OnAtlasObscura);
    }
}
