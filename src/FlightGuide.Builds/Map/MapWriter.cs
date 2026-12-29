using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace FlightGuide.Builds.Map;

/// <summary>Writes places into the new map in one go: each place itself, and its box for the location index. Nothing is kept until <see cref="Commit"/>.</summary>
/// <param name="counts">How many places each filter has: this adds to them.</param>
internal sealed class MapWriter(SqliteConnection db, Dictionary<string, int> counts) : IDisposable
{
    private const int Decimals = 5;                                    // about a metre

    private readonly SqliteTransaction transaction = db.BeginTransaction();

    private readonly RepeatedStatement insertPlace = new(
        db, "INSERT INTO places VALUES ($id, $name, $filter, $type, $lat, $lon, $points, $extra, $wikidata, $wikipedia)");

    private readonly RepeatedStatement insertBox = new(
        db, "INSERT INTO places_box VALUES (last_insert_rowid(), $minLat, $maxLat, $minLon, $maxLon)");

    public static void CreateTables(SqliteConnection db)
    {
        // The column "dish" holds the filter id: an older name, kept so maps you have already built keep working.
        db.Run("CREATE TABLE places (id TEXT, name TEXT, dish TEXT, type TEXT, lat REAL, lon REAL, points TEXT, extra TEXT, wikidata TEXT, wikipedia TEXT)");
        db.Run("CREATE VIRTUAL TABLE places_box USING rtree(rowid, min_lat, max_lat, min_lon, max_lon)");
    }

    /// <param name="points">In 1e-7 degrees: one for a point, more for a line or an outline.</param>
    public void Add(string id, MapTags tags, IReadOnlyList<(int Lat, int Lon)> points)
    {
        insertPlace.Run(
            id, tags.Name, tags.Filter, tags.Type, Degrees(points[0].Lat), Degrees(points[0].Lon),
            points.Count > 1 ? PointsJson(points) : null, tags.Extra, tags.Wikidata, tags.Wikipedia);
        insertBox.Run(
            Degrees(points.Min(point => point.Lat)), Degrees(points.Max(point => point.Lat)),
            Degrees(points.Min(point => point.Lon)), Degrees(points.Max(point => point.Lon)));
        counts[tags.Filter] = counts.GetValueOrDefault(tags.Filter) + 1;
    }

    public void Commit() => transaction.Commit();

    public void Dispose()
    {
        insertPlace.Dispose();
        insertBox.Dispose();
        transaction.Dispose();
    }

    /// <summary>[[lat, lon], ...]</summary>
    private static string PointsJson(IReadOnlyList<(int Lat, int Lon)> points)
    {
        var text = new StringBuilder("[");
        for (var i = 0; i < points.Count; i++)
        {
            text.Append(i == 0 ? "[" : ",[").Append(Rounded(points[i].Lat)).Append(',').Append(Rounded(points[i].Lon)).Append(']');
        }

        return text.Append(']').ToString();
    }

    private static string Rounded(int position) => Math.Round(Degrees(position), Decimals).ToString("R", CultureInfo.InvariantCulture);

    private static double Degrees(int position) => position / OsmPbf.UnitsPerDegree;
}
