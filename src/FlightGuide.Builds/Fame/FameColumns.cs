using FlightGuide.Core.Domain.Geography;
using Microsoft.Data.Sqlite;

namespace FlightGuide.Builds.Fame;

/// <summary>The articles of wiki.sqlite, and the columns that say how famous each one is.</summary>
internal static class FameColumns
{
    private static readonly (string Name, string Type)[] Added =
    [
        ("views", "INTEGER"), ("kind", "TEXT"), ("score", "REAL"), ("tour_score", "REAL"), ("tours", "TEXT"), ("ordinary_town", "INTEGER"), ("past", "TEXT"),
    ];

    public static List<ScoredArticle> ReadArticles(SqliteConnection db)
    {
        var onAtlasObscura = db.HasTable("atlas_obscura") ? "wikidata IN (SELECT qid FROM atlas_obscura)" : "0";
        var question = $"SELECT pageid, title, lat, lon, IFNULL(type, ''), wikidata, {onAtlasObscura}, lang, description, IFNULL(length, 0), year FROM articles";
        return db.Query(question, row => new ScoredArticle
        {
            PageId = row.GetInt64(0),
            Title = row.GetString(1),
            Where = new LatLon(row.GetDouble(2), row.GetDouble(3)),
            WikipediaType = row.GetString(4),
            Wikidata = row.TextOrNull(5),
            OnAtlasObscura = !row.IsDBNull(6) && row.GetInt64(6) != 0,
            Language = row.TextOrNull(7),
            Description = row.TextOrNull(8),
            Length = row.GetInt64(9),
            Year = row.IsDBNull(10) ? null : row.GetInt32(10),
        });
    }

    public static void Save(SqliteConnection db, IEnumerable<ScoredArticle> articles)
    {
        var there = db.ColumnsOf("articles");
        foreach (var (name, type) in Added.Where(column => !there.Contains(column.Name)))
        {
            db.Run($"ALTER TABLE articles ADD COLUMN {name} {type}");
        }

        using (var transaction = db.BeginTransaction())
        using (var update = new RepeatedStatement(
            db, "UPDATE articles SET views = $views, kind = $kind, score = $score, tour_score = $tourScore, tours = $tours, ordinary_town = $ordinary,"
                + " past = $past WHERE pageid = $page"))
        {
            foreach (var article in articles)
            {
                update.Run(
                    (long)Math.Round(article.Views), article.Kind, article.Score, article.TourScore,
                    article.Tours.Count == 0 ? null : string.Join(' ', article.Tours), article.OrdinaryTown ? 1 : 0, article.Past, article.PageId);
            }

            transaction.Commit();
        }

        db.SaveInfo("fame", Database.NowText());
        db.SaveInfo("built", Database.NowText());                    // so FlightGuide offers it as an update
    }

    /// <summary>The score of each article with at least this many views, by Wikidata number. Nothing when the file has no scores yet.</summary>
    public static Dictionary<string, double> ReadScores(string path, double leastViews)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        using var db = Database.OpenToRead(path);
        if (!db.ColumnsOf("articles").Contains("score"))
        {
            return [];
        }

        var rows = db.Query(
            "SELECT wikidata, score FROM articles WHERE wikidata IS NOT NULL AND score IS NOT NULL AND views >= $least",
            row => (Wikidata: row.GetString(0), Score: row.GetDouble(1)), ("$least", leastViews));
        return rows.DistinctBy(row => row.Wikidata).ToDictionary(row => row.Wikidata, row => row.Score);
    }
}
