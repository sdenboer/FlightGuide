using Microsoft.Data.Sqlite;

namespace FlightGuide.Builds.Wikipedia;

/// <summary>Writes the articles into a new wiki.sqlite.</summary>
internal static class WikipediaFile
{
    public static void CreateTables(SqliteConnection db)
    {
        db.Run("CREATE TABLE articles (pageid INTEGER PRIMARY KEY, title TEXT, lat REAL, lon REAL, type TEXT,"
               + " length INTEGER, languages INTEGER, lang TEXT, wikidata TEXT, description TEXT, year INTEGER)");
        db.Run("CREATE TABLE types (wikidata TEXT, type TEXT, PRIMARY KEY (wikidata, type)) WITHOUT ROWID");
    }

    public static void AddArticles(SqliteConnection db, IEnumerable<WikipediaArticle> articles)
    {
        using var insert = new RepeatedStatement(
            db, "INSERT INTO articles (title, lat, lon, type, length, languages, lang, wikidata, description, year)"
                + " VALUES ($title, $lat, $lon, $type, $length, $languages, $lang, $wikidata, $description, $year)");
        foreach (var article in articles)
        {
            insert.Run(
                article.Title, article.Lat, article.Lon, article.Type, article.Length, article.Languages, article.Language, article.Wikidata,
                article.Description, article.Year);
        }
    }

    /// <summary>The Wikidata types of the events and well-known places, in a table of their own.</summary>
    public static void AddTypes(SqliteConnection db, IEnumerable<WikipediaArticle> articles)
    {
        using var insert = new RepeatedStatement(db, "INSERT OR IGNORE INTO types (wikidata, type) VALUES ($wikidata, $type)");
        foreach (var article in articles)
        {
            foreach (var type in article.Types ?? new HashSet<string>())
            {
                insert.Run(article.Wikidata, type);
            }
        }
    }

    public static void AddLocationIndex(SqliteConnection db) => db.Run("CREATE INDEX articles_lat_lon ON articles (lat, lon)");
}
