using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;
using Microsoft.Data.Sqlite;

namespace FlightGuide.Data;

/// <summary>
/// Places from the map database (an R*Tree of outlines) and the Wikipedia database. Both files are only read,
/// and closed after every query, so a rebuild can replace them.
/// </summary>
internal sealed class SqlitePlaceStore(string mapPath, string wikipediaPath, FilterCatalog catalog) : IPlaceStore
{
    private const string InBox = "b.max_lat >= $minLat AND b.min_lat <= $maxLat AND b.max_lon >= $minLon AND b.min_lon <= $maxLon";

    private const string BoxColumns = "b.min_lat, b.max_lat, b.min_lon, b.max_lon";

    private readonly BigOutlines bigOutlines = new();
    private readonly SearchedArea<MapPeak> peaksAround = new();
    private readonly ConcurrentDictionary<string, SearchedArea<Place>> placesAround = new();

    public IReadOnlyList<Place> MapPlacesIn(
        MapBox box, IReadOnlySet<string>? filterIds, string? nameContains = null, IReadOnlySet<string>? orWikidata = null)
    {
        using var db = Open(mapPath);
        return [.. PlacesIn(db, box, filterIds, nameContains, orWikidata).Select(found => found.Item)];
    }

    public IReadOnlyList<Place> MapPlacesAround(MapBox box, string filterId)
    {
        using var db = Open(mapPath);
        return placesAround.GetOrAdd(filterId, _ => new SearchedArea<Place>())
            .In(box, MapFileVersion.Of(mapPath), area => PlacesIn(db, area, new HashSet<string> { filterId }));
    }

    private List<OnMap<Place>> PlacesIn(
        SqliteConnection db, MapBox box, IReadOnlySet<string>? filterIds, string? nameContains = null, IReadOnlySet<string>? orWikidata = null)
    {
        // The column "dish" holds the filter id: an older name, kept so maps you have already built keep working.
        var version = MapFileVersion.Of(mapPath);                    // cannot change while the file is open
        var remembered = bigOutlines.ForQuestion(version);

        // The columns after the outline cost as much to read as the outline itself, so a remembered place gives none of them.
        var isRemembered = $"+b.rowid IN ({string.Join(",", remembered.Keys)})";
        string UnlessRemembered(string column) => $"CASE WHEN {isRemembered} THEN NULL ELSE p.{column} END";
        var sql = "SELECT p.id, p.name, p.dish, p.type, p.lat, p.lon, "
                  + $"{UnlessRemembered("points")}, {UnlessRemembered("extra")}, {UnlessRemembered("wikidata")}, {UnlessRemembered("wikipedia")}, b.rowid, "
                  + $"{BoxColumns} "
                  + $"FROM places_box b JOIN places p ON p.rowid = b.rowid WHERE {InBox}";
        var parameters = BoxParameters(box);
        if (filterIds is not null)
        {
            var isWanted = $"p.dish IN ({ListOf("filter", filterIds, parameters)})";
            sql += orWikidata is null ? $" AND {isWanted}" : $" AND ({isWanted} OR {isRemembered} OR p.wikidata IN ({ListOf("number", orWikidata, parameters)}))";
        }

        sql += NameCondition("p.name", nameContains, parameters);

        return [.. db.Query(sql, PlaceOf, parameters).OfType<OnMap<Place>>()];

        OnMap<Place>? PlaceOf(SqliteDataReader row)
        {
            var place = remembered.GetValueOrDefault(row.GetInt64(10));
            var wikidata = place is null ? row.TextOrNull(8) : place.Wikidata;
            if (!IsWanted(row, wikidata, filterIds, orWikidata))
            {
                return null;
            }

            place ??= MapPlaceOf(row);
            bigOutlines.Found(version, row.GetInt64(10), place);
            return new OnMap<Place>(place, BoxOf(row, 11));
        }
    }

    /// <param name="firstColumn">Where the <see cref="BoxColumns"/> begin.</param>
    private static MapBox BoxOf(SqliteDataReader row, int firstColumn) => new(
        row.GetDouble(firstColumn), row.GetDouble(firstColumn + 1), row.GetDouble(firstColumn + 2), row.GetDouble(firstColumn + 3));

    /// <summary>Asked again here: the type may belong to another filter now than when the map was built.</summary>
    private bool IsWanted(SqliteDataReader row, string? wikidata, IReadOnlySet<string>? filterIds, IReadOnlySet<string>? orWikidata)
    {
        var storedFilter = row.GetString(2);
        return filterIds is null
            || (filterIds.Contains(storedFilter) && filterIds.Contains(catalog.MapFilterOf(row.GetString(3), storedFilter)))
            || (wikidata is not null && orWikidata?.Contains(wikidata) == true);
    }

    private Place MapPlaceOf(SqliteDataReader row)
    {
        var type = row.GetString(3);
        var extra = ExtraOf(row, 7);
        var points = row.TextOrNull(6) is { } json ? PointsOf(json) : [new LatLon(row.GetDouble(4), row.GetDouble(5))];
        return new Place(
            row.GetString(0), row.GetString(1), type, PlaceSource.Map, catalog.MapFilterOf(type, row.GetString(2)), points,
            HasWikipediaArticle: HasArticle(extra), Code: TextOf(extra, "icao"), Wikidata: row.TextOrNull(8),
            MapArticle: ArticleTitle.FromMapTag(row.TextOrNull(9)));
    }

    public IReadOnlyList<MapPeak> MapPeaksIn(MapBox box)
    {
        using var db = Open(mapPath);
        return peaksAround.In(box, MapFileVersion.Of(mapPath), area => PeaksIn(db, area));
    }

    private static List<OnMap<MapPeak>> PeaksIn(SqliteConnection db, MapBox box)
    {
        var sql = $"SELECT p.name, p.lat, p.lon, p.extra, {BoxColumns} FROM places_box b JOIN places p ON p.rowid = b.rowid "
                           + $"WHERE {InBox} "
                           + "AND p.type IN ('natural peak', 'natural volcano') AND p.extra LIKE '%ele%'";
        return db.Query(
            sql,
            row =>
            {
                var extra = ExtraOf(row, 3);
                return new OnMap<MapPeak>(
                    new MapPeak(row.GetString(0), new LatLon(row.GetDouble(1), row.GetDouble(2)), TextOf(extra, "ele"), HasArticle(extra)),
                    BoxOf(row, 4));
            },
            BoxParameters(box));
    }

    public IReadOnlyList<Place> WikipediaPlacesIn(MapBox box, IReadOnlySet<string>? ticked, string? nameContains = null) =>
        Articles(box, ticked, nameContains, least: null);

    public IReadOnlyList<Place> ScoredPlacesIn(MapBox box, double leastScore, double leastTourScore) =>
        Articles(box, ticked: null, nameContains: null, least: (leastScore, leastTourScore));

    public IReadOnlyList<Place> ArticlesOf(IReadOnlyList<ListedPlace> places, MapBox box)
    {
        var parameters = BoxParameters(box);
        var numbers = ListOf("number", places.Select(place => place.Wikidata).OfType<string>(), parameters);
        var names = ListOf("title", places.Select(place => place.Name), parameters);
        return Articles($" AND (wikidata IN ({numbers}) OR title IN ({names}))", parameters, ticked: null);
    }

    public IReadOnlyList<Place> AreaArticles(IReadOnlyList<string> numbers, IReadOnlyList<string> titles)
    {
        List<(string Name, object? Value)> parameters = [("$area", PlaceKind.Area), ("$english", LocalName.English)];
        var wantedNumbers = ListOf("number", numbers, parameters);
        var wantedTitles = ListOf("title", titles, parameters);
        return ArticlesWhere(
            $"kind = $area AND lang = $english AND (wikidata IN ({wantedNumbers}) OR title COLLATE NOCASE IN ({wantedTitles}))", parameters, ticked: null);
    }

    public IReadOnlyList<Place> LandscapeArticles(IReadOnlyList<string> numbers)
    {
        List<(string Name, object? Value)> parameters = [("$area", PlaceKind.Area), ("$sight", PlaceKind.Sight), ("$english", LocalName.English)];
        var wantedNumbers = ListOf("number", numbers, parameters);
        return ArticlesWhere($"kind IN ($area, $sight) AND lang = $english AND wikidata IN ({wantedNumbers})", parameters, ticked: null);
    }

    public IReadOnlyList<PastArticle> PastArticlesIn(MapBox box)
    {
        using var db = Open(wikipediaPath);
        if (!db.ColumnsOf("articles").Contains("past"))
        {
            return [];
        }

        return db.Query(
            "SELECT pageid, title, lat, lon, lang, wikidata, description, past, views FROM articles "
                + "WHERE lat BETWEEN $minLat AND $maxLat AND lon BETWEEN $minLon AND $maxLon AND past IS NOT NULL",
            row => new PastArticle(
                new Place(
                    $"wiki:{row.GetInt64(0)}", row.GetString(1), "Wikipedia article", PlaceSource.Wikipedia, null, [new LatLon(row.GetDouble(2), row.GetDouble(3))],
                    HasWikipediaArticle: true, Language: row.TextOrNull(4), Wikidata: row.TextOrNull(5), Description: row.TextOrNull(6)),
                row.GetString(7), row.GetInt64(8)),
            BoxParameters(box));
    }

    private List<Place> Articles(MapBox box, IReadOnlySet<string>? ticked, string? nameContains, (double Score, double TourScore)? least)
    {
        var parameters = BoxParameters(box);
        var condition = NameCondition("title", nameContains, parameters);
        if (least is { } minimum)
        {
            // Asked in the query itself: a wide box holds tens of thousands of articles, and only a few dozen are this famous.
            parameters.Add(("$leastScore", minimum.Score));
            parameters.Add(("$leastTourScore", minimum.TourScore));
            condition += " AND ((score > 0 AND score >= $leastScore) OR (tour_score > 0 AND tour_score >= $leastTourScore))";
        }

        return Articles(condition, parameters, ticked);
    }

    /// <summary>The articles in the box of the <paramref name="parameters"/> that meet the <paramref name="condition"/> too.</summary>
    private List<Place> Articles(string condition, List<(string Name, object? Value)> parameters, IReadOnlySet<string>? ticked) =>
        ArticlesWhere("lat BETWEEN $minLat AND $maxLat AND lon BETWEEN $minLon AND $maxLon" + condition, parameters, ticked);

    private List<Place> ArticlesWhere(string condition, List<(string Name, object? Value)> parameters, IReadOnlySet<string>? ticked)
    {
        using var db = Open(wikipediaPath);
        var sql = "SELECT pageid, title, lat, lon, type, lang, wikidata, description, year, kind, score, tour_score, tours, ordinary_town, "
                  + $"{WikidataTypesColumn(parameters)}, (SELECT a.slug FROM atlas_obscura a WHERE a.qid = articles.wikidata) FROM articles "
                  + "WHERE " + condition;
        return db.Query(sql, row => ArticleOf(row, ticked), parameters);
    }

    private Place ArticleOf(SqliteDataReader row, IReadOnlySet<string>? ticked)
    {
        var wikipediaType = row.TextOrNull(4) ?? "";
        var wikidataTypes = row.TextOrNull(14)?.Split(' ').ToHashSet() ?? [];
        var filter = catalog.WikidataFilterOf(wikidataTypes, ticked) ?? catalog.WikipediaFilterOf(wikipediaType);
        double Number(int column) => row.IsDBNull(column) ? 0 : row.GetDouble(column);
        return new Place(
            $"wiki:{row.GetInt64(0)}", row.GetString(1), $"Wikipedia {(wikipediaType.Length > 0 ? wikipediaType : "article")}",
            PlaceSource.Wikipedia, filter, [new LatLon(row.GetDouble(2), row.GetDouble(3))], HasWikipediaArticle: true,
            Language: row.TextOrNull(5), Wikidata: row.TextOrNull(6), Description: row.TextOrNull(7), Year: row.IsDBNull(8) ? null : row.GetInt32(8),
            AtlasObscuraSlug: row.TextOrNull(15), Kind: row.TextOrNull(9), Score: Number(10), TourScore: Number(11), Tours: row.TextOrNull(12)?.Split(' '),
            OrdinaryTown: Number(13) != 0, HasBroadType: catalog.IsBroad(filter));
    }

    /// <summary>A column with the article's Wikidata types that a filter asks for, separated by spaces; NULL when there are none.</summary>
    private string WikidataTypesColumn(List<(string Name, object? Value)> parameters)
    {
        var wanted = catalog.WikidataTypesInUse;
        parameters.AddRange(wanted.Select((type, i) => ($"$type{i}", (object?)type)));
        var list = string.Join(",", wanted.Select((_, i) => $"$type{i}"));
        return $"(SELECT group_concat(t.type, ' ') FROM types t WHERE t.wikidata = articles.wikidata AND t.type IN ({list}))";
    }

    private static List<(string Name, object? Value)> BoxParameters(MapBox box) =>
    [
        ("$minLat", box.MinLatitude), ("$maxLat", box.MaxLatitude), ("$minLon", box.MinLongitude), ("$maxLon", box.MaxLongitude),
    ];

    /// <summary>Adds the values as parameters and gives their names, for between the brackets of an IN.</summary>
    private static string ListOf(string name, IEnumerable<string> values, List<(string Name, object? Value)> parameters)
    {
        var added = values.Distinct().Select((value, i) => ($"${name}{i}", (object?)value)).ToList();
        parameters.AddRange(added);
        return string.Join(",", added.Select(parameter => parameter.Item1));
    }

    private static string NameCondition(string column, string? nameContains, List<(string Name, object? Value)> parameters)
    {
        if (string.IsNullOrEmpty(nameContains))
        {
            return "";
        }

        parameters.Add(("$name", $"%{nameContains}%"));
        return $" AND {column} LIKE $name";
    }

    private static SqliteConnection Open(string path) =>
        File.Exists(path) ? Database.OpenToRead(path) : throw new DataNotBuiltException("not downloaded yet");

    private static JsonElement ExtraOf(SqliteDataReader row, int column)
    {
        return JsonDocument.Parse(row.TextOrNull(column) ?? "{}").RootElement;
    }

    private static List<LatLon> PointsOf(string json)
    {
        // Number by number: a list for each pair would take several times the memory of the points themselves.
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        var points = new List<LatLon>();
        double? latitude = null;
        while (reader.Read())
        {
            if (reader.TokenType != JsonTokenType.Number)
            {
                continue;
            }

            if (latitude is null)
            {
                latitude = reader.GetDouble();
                continue;
            }

            points.Add(new LatLon(latitude.Value, reader.GetDouble()));
            latitude = null;
        }

        return points;
    }

    private static string? TextOf(JsonElement extra, string property)
    {
        if (!extra.TryGetProperty(property, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }

    private static bool HasArticle(JsonElement extra) => extra.TryGetProperty("wiki", out var wiki) && IsTruthy(wiki);

    private static bool IsTruthy(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.Number => value.GetDouble() != 0,
        JsonValueKind.String => value.GetString()!.Length > 0,
        _ => false,
    };
}
