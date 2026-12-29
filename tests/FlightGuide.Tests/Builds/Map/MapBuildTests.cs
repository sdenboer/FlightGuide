using FlightGuide.Builds.Map;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Data;
using Microsoft.Data.Sqlite;

namespace FlightGuide.Tests.Builds.Map;

/// <summary>The .NET map build, on a tiny made-up .osm.pbf file.</summary>
public sealed class MapBuildTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-map-").FullName;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }

    private string Source => Path.Combine(folder, "test.osm.pbf");

    private string Output => Path.Combine(folder, "map.sqlite");

    private static readonly TestNode[] Nodes =
    [
        new(1, 52.0, 5.0, "natural=peak", "name=Big Hill", "ele=300", "wikidata=Q123"),
        new(2, 52.1, 5.1),
        new(3, 52.2, 5.3),
        new(4, 52.3, 5.4, "natural=peak"),                                      // no name
        new(5, 52.4, 5.5, "name=Dorp", "name:en=Village", "place=village"),     // the English name, whatever the tag order
        new(6, -33.9, -70.6, "place=hamlet", "name=Sur"),
        new(7, 52.5, 5.6, "amenity=bench", "name=Bench"),                       // no filter
    ];

    private static readonly TestWay[] Ways =
    [
        new(10, [2, 3, 1], "waterway=river", "name=Rhine", "wikipedia=en:Rhine"),
        new(11, [3, 2], "highway=motorway", "ref=A12"),                        // a road is known by its number
        new(12, [2, 3], "waterway=river"),                                      // no name
        new(13, [2, 99], "waterway=river", "name=Half"),                        // one of its nodes is not in the file
        new(14, [1, 2], "waterway=canal", "natural=water", "name=Both"),        // the first filter tag decides
    ];

    private void Build(bool sorted = true, bool zlib = true) => Build(Nodes, Ways, null, sorted, zlib);

    private void Build(TestNode[] nodes, TestWay[] ways, TestRelation[]? relations, bool sorted = true, bool zlib = true)
    {
        PbfFiles.Write(Source, nodes, ways, sorted, zlib, relations);
        new MapBuild(FilterCatalogFile.Load().MapFilters, Source, Output, Path.Combine(folder, "work"), _ => { }).Run();
    }

    private Dictionary<string, (string Name, string Dish, string Type, double Lat, double Lon, string? Points, string? Extra, string? Wikidata, string? Wikipedia)> Places()
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Output, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT id, name, dish, type, lat, lon, points, extra, wikidata, wikipedia FROM places";
        using var rows = command.ExecuteReader();
        var found = new Dictionary<string, (string, string, string, double, double, string?, string?, string?, string?)>();
        while (rows.Read())
        {
            string? Text(int column) => rows.IsDBNull(column) ? null : rows.GetString(column);
            found[rows.GetString(0)] = (rows.GetString(1), rows.GetString(2), rows.GetString(3), rows.GetDouble(4), rows.GetDouble(5), Text(6), Text(7), Text(8), Text(9));
        }

        return found;
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Named_places_with_a_filter_tag_are_kept_and_the_rest_left_out(bool sorted, bool zlib)
    {
        Build(sorted, zlib);

        Assert.Equal(
            ["osm:node:1", "osm:node:5", "osm:node:6", "osm:way:10", "osm:way:11", "osm:way:14"],
            Places().Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_point_keeps_its_filter_type_location_and_extras()
    {
        Build();

        var peak = Places()["osm:node:1"];
        Assert.Equal(("Big Hill", "peaks", "natural peak", 52.0, 5.0), (peak.Name, peak.Dish, peak.Type, peak.Lat, peak.Lon));
        Assert.Null(peak.Points);
        Assert.Equal("Q123", peak.Wikidata);
        Assert.Contains("\"ele\":\"300\"", peak.Extra, StringComparison.Ordinal);
        Assert.Contains("\"wiki\":1", peak.Extra, StringComparison.Ordinal);
    }

    [Fact]
    public void The_english_name_wins_and_places_south_and_west_are_fine()
    {
        Build();

        var places = Places();
        Assert.Equal(("Village", "villages"), (places["osm:node:5"].Name, places["osm:node:5"].Dish));
        Assert.Equal((-33.9, -70.6), (places["osm:node:6"].Lat, places["osm:node:6"].Lon));
    }

    [Fact]
    public void A_line_gets_the_points_of_its_nodes_in_order()
    {
        Build();

        var river = Places()["osm:way:10"];
        Assert.Equal(("Rhine", "rivers", "waterway river"), (river.Name, river.Dish, river.Type));
        Assert.Equal("[[52.1,5.1],[52.2,5.3],[52,5]]", river.Points);
        Assert.Equal((52.1, 5.1), (river.Lat, river.Lon));
        Assert.Equal("en:Rhine", river.Wikipedia);
    }

    [Fact]
    public void A_motorway_is_known_by_its_number_and_the_first_filter_tag_decides()
    {
        Build();

        var places = Places();
        Assert.Equal(("A12", "roads"), (places["osm:way:11"].Name, places["osm:way:11"].Dish));
        Assert.Equal("canals", places["osm:way:14"].Dish);
    }

    /// <summary>A square of 1 degree at nodes 1 to 4, and a small one at 5 to 8.</summary>
    private static readonly TestNode[] Corners =
    [
        new(1, 50, 5), new(2, 50, 6), new(3, 51, 6), new(4, 51, 5),
        new(5, 53, 5), new(6, 53, 5.1), new(7, 53.1, 5.1), new(8, 53.1, 5),
    ];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_big_lake_of_several_ways_becomes_one_closed_outline(bool sorted)
    {
        Build(
            Corners, [new(10, [1, 2, 3]), new(11, [1, 4, 3])],                 // the second one runs the other way
            [new(20, [(10, "outer"), (11, "outer")], "type=multipolygon", "natural=water", "name=Big Lake", "wikidata=Q6")], sorted);

        var (id, lake) = Assert.Single(Places());
        Assert.Equal(("osm:relation:20", "Big Lake", "lakes", "natural water", "Q6"), (id, lake.Name, lake.Dish, lake.Type, lake.Wikidata));
        Assert.Equal("[[50,5],[50,6],[51,6],[51,5],[50,5]]", lake.Points);
    }

    [Fact]
    public void Of_several_pieces_the_largest_counts_and_the_holes_do_not()
    {
        Build(
            Corners, [new(10, [5, 6, 7, 8, 5]), new(11, [1, 2, 3, 4, 1])],
            [
                new(20, [(10, "outer"), (11, "outer")], "type=boundary", "boundary=national_park", "name=Two Pieces"),
                new(21, [(10, "outer"), (11, "inner")], "type=multipolygon", "natural=water", "name=With Island"),
            ]);

        var places = Places();
        Assert.Equal(50, places["osm:relation:20"].Lat);
        Assert.Equal(53, places["osm:relation:21"].Lat);
    }

    [Theory]
    [InlineData("type=multipolygon", "natural=water")]                          // no name
    [InlineData("type=route", "natural=water", "name=Not an Area")]
    [InlineData("type=boundary", "place=town", "name=Already a Point")]
    public void Other_relations_are_left_out(params string[] tags)
    {
        Build(Corners, [new(10, [1, 2, 3, 4, 1])], [new(20, [(10, "outer")], tags)]);

        Assert.Empty(Places());
    }

    [Fact]
    public void An_area_with_a_missing_way_is_left_out()
    {
        Build(Corners, [new(10, [1, 2, 3])], [new(20, [(10, "outer"), (99, "outer")], "type=multipolygon", "natural=water", "name=Half a Lake")]);

        Assert.Empty(Places());
    }

    [Fact]
    public void The_location_index_finds_a_line_by_its_outline()
    {
        Build();

        var store = new SqlitePlaceStore(Output, Path.Combine(folder, "no-wiki.sqlite"), FilterCatalogFile.Load());
        var found = store.MapPlacesIn(new MapBox(52.15, 52.18, 5.2, 5.25), null);

        Assert.Contains(found, place => place.Name == "Rhine");
        Assert.DoesNotContain(found, place => place.Name == "Big Hill");
    }

    [Fact]
    public void The_info_says_what_was_built()
    {
        Build();

        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Output, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT value FROM info WHERE key = 'counts'";
        var counts = (string)command.ExecuteScalar()!;
        Assert.Contains("\"rivers\":1", counts, StringComparison.Ordinal);
        Assert.Contains("\"peaks\":1", counts, StringComparison.Ordinal);
    }

    [Fact]
    public void A_damaged_file_leaves_the_old_map_alone()
    {
        File.WriteAllText(Output, "the old map");
        File.WriteAllBytes(Source, [0, 0, 0, 9, 1, 2, 3]);

        Assert.ThrowsAny<Exception>(() => new MapBuild(FilterCatalogFile.Load().MapFilters, Source, Output, Path.Combine(folder, "work"), _ => { }).Run());

        Assert.Equal("the old map", File.ReadAllText(Output));
    }

    [Fact]
    public void Needed_nodes_are_found_again_by_id_far_apart_too()
    {
        var locations = new NodeLocations();
        long[] ids = [5, 6, 64, 511, 512, 513, 70_000_000, 13_000_000_000];
        foreach (var id in ids)
        {
            locations.Need(id);
        }

        locations.Freeze();
        foreach (var id in ids)
        {
            locations.Found(id, (int)(id % 1000), -(int)(id % 777));
        }

        locations.Found(7, 1, 1);                                            // not needed: ignored

        Assert.Equal(ids.Length, locations.Count);
        Assert.All(ids, id =>
        {
            Assert.True(locations.TryGet(id, out var lat, out var lon));
            Assert.Equal(((int)(id % 1000), -(int)(id % 777)), (lat, lon));
        });
        Assert.False(locations.TryGet(7, out _, out _));
    }
}
