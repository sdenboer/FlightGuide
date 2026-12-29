using System.Text.Json;
using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Data;
using Microsoft.Data.Sqlite;

namespace FlightGuide.Tests;

/// <summary>A fresh data folder with a small made-up map and Wikipedia, for one test.</summary>
internal sealed class TempData : IDisposable
{
    public static readonly FilterCatalog Catalog = FilterCatalogFile.Load();

    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-test-").FullName;

    public string MapPath => Path.Combine(folder, "map.sqlite");

    public string WikipediaPath => Path.Combine(folder, "wiki.sqlite");

    internal SqlitePlaceStore Store => new(MapPath, WikipediaPath, Catalog);

    /// <summary>rows: id, name, OpenStreetMap type, outline (one point or more) and extra tags as JSON (or null).</summary>
    public void MakeMap(params (string Id, string Name, string Type, LatLon[] Points, string? Extra)[] rows)
    {
        using var db = Open(MapPath);
        Run(db, "CREATE TABLE IF NOT EXISTS places (id TEXT, name TEXT, dish TEXT, type TEXT, lat REAL, lon REAL, points TEXT, extra TEXT, wikidata TEXT, wikipedia TEXT)");
        Run(db, "CREATE VIRTUAL TABLE IF NOT EXISTS places_box USING rtree(rowid, min_lat, max_lat, min_lon, max_lon)");
        foreach (var (id, name, type, points, extra) in rows)
        {
            var pointsJson = points.Length > 1 ? JsonSerializer.Serialize(points.Select(p => new[] { p.Latitude, p.Longitude })) : null;
            Run(db, "INSERT INTO places (id, name, dish, type, lat, lon, points, extra) VALUES ($id, $name, $dish, $type, $lat, $lon, $points, $extra)",
                ("$id", id), ("$name", name), ("$dish", Catalog.MapFilterOf(type, "")), ("$type", type),
                ("$lat", points[0].Latitude), ("$lon", points[0].Longitude), ("$points", pointsJson), ("$extra", extra));
            Run(db, "INSERT INTO places_box VALUES (last_insert_rowid(), $minLat, $maxLat, $minLon, $maxLon)",
                ("$minLat", points.Min(p => p.Latitude)), ("$maxLat", points.Max(p => p.Latitude)),
                ("$minLon", points.Min(p => p.Longitude)), ("$maxLon", points.Max(p => p.Longitude)));
        }
    }

    /// <summary>
    /// rows: page id, title, spot, Wikipedia type and fame score. The kind goes by the Wikipedia type, as for an article that Wikidata
    /// has no kinds for.
    /// </summary>
    public void MakeWikipedia(params (int PageId, string Title, LatLon Spot, string Type, int Score)[] rows)
    {
        using var db = Open(WikipediaPath);
        Run(db, "CREATE TABLE IF NOT EXISTS articles (pageid INTEGER PRIMARY KEY, title TEXT, lat REAL, lon REAL, type TEXT, length INTEGER, "
                + "languages INTEGER, lang TEXT, wikidata TEXT, description TEXT, year INTEGER, "
                + "views INTEGER, kind TEXT, score REAL, tour_score REAL, tours TEXT, ordinary_town INTEGER)");
        Run(db, "CREATE TABLE IF NOT EXISTS types (wikidata TEXT, type TEXT, PRIMARY KEY (wikidata, type)) WITHOUT ROWID");
        Run(db, "CREATE TABLE IF NOT EXISTS atlas_obscura (qid TEXT PRIMARY KEY, slug TEXT NOT NULL, lat REAL NOT NULL, lon REAL NOT NULL, label TEXT NOT NULL)");
        foreach (var (pageId, title, spot, type, score) in rows)
        {
            Run(db, "INSERT INTO articles (pageid, title, lat, lon, type, kind, score, tour_score, ordinary_town) VALUES ($id, $title, $lat, $lon, $type, $kind, $score, 0, 0)",
                ("$id", pageId), ("$title", title), ("$lat", spot.Latitude), ("$lon", spot.Longitude), ("$type", type), ("$score", score),
                ("$kind", TestGuide.Rules.KindWithoutWikidata.GetValueOrDefault(type, PlaceKind.No)));
        }
    }

    /// <summary>Gives a place of the map OpenStreetMap's wikipedia tag.</summary>
    public void TagWithArticle(string id, string wikipedia)
    {
        using var db = Open(MapPath);
        Run(db, "UPDATE places SET wikipedia = $wikipedia WHERE id = $id", ("$wikipedia", wikipedia), ("$id", id));
    }

    /// <summary>Gives a place of the map OpenStreetMap's wikidata tag.</summary>
    public void TagWithWikidata(string id, string wikidata)
    {
        using var db = Open(MapPath);
        Run(db, "UPDATE places SET wikidata = $wikidata WHERE id = $id", ("$wikidata", wikidata), ("$id", id));
    }

    /// <summary>Changes the file by hand, for what the other methods do not make.</summary>
    public void ChangeWikipedia(string sql)
    {
        using var db = Open(WikipediaPath);
        Run(db, sql);
    }

    /// <summary>Gives articles a Wikidata number and their Wikidata types, as the .NET build stores them.</summary>
    public void AddWikidataTypes(params (int PageId, string Wikidata, string[] Types)[] rows)
    {
        using var db = Open(WikipediaPath);
        foreach (var (pageId, wikidata, types) in rows)
        {
            Run(db, "UPDATE articles SET wikidata = $wikidata WHERE pageid = $id", ("$wikidata", wikidata), ("$id", pageId));
            foreach (var type in types)
            {
                Run(db, "INSERT INTO types VALUES ($wikidata, $type)", ("$wikidata", wikidata), ("$type", type));
            }
        }
    }

    public void DeleteMap() => File.Delete(MapPath);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static void Run(SqliteConnection db, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        command.ExecuteNonQuery();
    }
}
