using Microsoft.Data.Sqlite;

namespace FlightGuide.Builds.Wikipedia;

/// <summary>
/// The atlas_obscura table of wiki.sqlite: the Atlas Obscura page of each article that has one, found by its Wikidata number.
/// Atlas Obscura places without an article are not kept: most are statues, plaques and shops, too small to see from the air.
/// </summary>
internal static class AtlasObscuraTable
{
    /// <summary>
    /// Puts the places that are an article of the file in the table, in place of what was there, and says how many. Run after the
    /// articles are in.
    /// </summary>
    public static void Replace(SqliteConnection db, AtlasObscuraList found, Action<string> report)
    {
        db.Run("DROP TABLE IF EXISTS atlas_obscura");
        db.Run("CREATE TABLE atlas_obscura (qid TEXT PRIMARY KEY, slug TEXT NOT NULL, lat REAL NOT NULL, lon REAL NOT NULL, label TEXT NOT NULL)");
        using (var insert = new RepeatedStatement(db, "INSERT OR IGNORE INTO atlas_obscura (qid, slug, lat, lon, label) VALUES ($qid, $slug, $lat, $lon, $label)"))
        {
            foreach (var place in found.Places)
            {
                insert.Run(place.Wikidata, place.Slug, place.Lat, place.Lon, place.Label);
            }
        }

        // SQLite gathers the articles' numbers once, then checks each Atlas Obscura place against them.
        db.Run("DELETE FROM atlas_obscura WHERE qid NOT IN (SELECT wikidata FROM articles WHERE wikidata IS NOT NULL)");
        var kept = db.Query("SELECT COUNT(*) FROM atlas_obscura", row => row.GetInt64(0)).Single();
        report($"Atlas Obscura: {found.ItemsFound:N0} items in Wikidata, {found.Places.Count:N0} with a position; {kept:N0} are a Wikipedia place and got the flag");
    }
}
