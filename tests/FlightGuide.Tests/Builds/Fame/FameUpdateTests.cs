using System.IO.Compression;
using System.Net;
using FlightGuide.Builds;
using FlightGuide.Builds.Fame;
using FlightGuide.Data;
using FlightGuide.Tests.Fakes;
using Microsoft.Data.Sqlite;

namespace FlightGuide.Tests.Builds.Fame;

/// <summary>The fame build on a tiny wiki.sqlite, with made-up page views and a made-up Wikidata.</summary>
public sealed class FameUpdateTests : IDisposable
{
    private const string Entity = "http://www.wikidata.org/entity/";
    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-fame-").FullName;
    private readonly List<string> questions = [];
    private readonly List<string> reports = [];
    private bool wikidataAnswersAboutKinds = true;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private string Wiki => Path.Combine(folder, "wiki.sqlite");

    [Fact]
    public async Task Every_article_gets_its_kind_scores_and_tours()
    {
        MakeWiki();

        await Update().RunAsync(CancellationToken.None);

        var rows = Rows();
        Assert.Equal(("sight", "history architecture curiosities", 0), (rows["Castle"].Kind, rows["Castle"].Tours, rows["Castle"].Ordinary));
        Assert.True(rows["Castle"].Score > 0);
        Assert.Equal(("town", null, 1), (rows["Bigtown"].Kind, rows["Bigtown"].Tours, rows["Bigtown"].Ordinary));
        Assert.Equal(("no", 0.0), (rows["Bank"].Kind, rows["Bank"].Score));
        Assert.Equal((null, 0.0, 0), (rows["Unread shed"].Kind, rows["Unread shed"].Score, rows["Unread shed"].Ordinary));
        Assert.Equal(("town", 0.0, 1), (rows["Unread hamlet"].Kind, rows["Unread hamlet"].Score, rows["Unread hamlet"].Ordinary));
        Assert.DoesNotContain(questions, question => question.Contains("wd:Q5 ") || question.Contains("wd:Q4 "));            // hardly read: not asked about
        Assert.False(File.Exists(Wiki + ".new"));
    }

    [Fact]
    public async Task A_request_without_an_answer_leaves_the_file_alone_and_the_next_run_only_asks_what_is_missing()
    {
        MakeWiki();
        var before = File.ReadAllBytes(Wiki);
        wikidataAnswersAboutKinds = false;

        var problem = await Assert.ThrowsAsync<InvalidOperationException>(() => Update().RunAsync(CancellationToken.None));

        Assert.Contains("1 Wikidata requests", problem.Message);
        Assert.Equal(before, File.ReadAllBytes(Wiki));
        Assert.False(File.Exists(Wiki + ".new"));

        wikidataAnswersAboutKinds = true;
        questions.Clear();
        await Update().RunAsync(CancellationToken.None);
        Assert.All(questions, question => Assert.Contains("P279", question));                                               // the articles were answered before
        Assert.Equal("sight", Rows()["Castle"].Kind);

        questions.Clear();
        await Update().RunAsync(CancellationToken.None);
        Assert.Empty(questions);
        Assert.Contains(reports, line => line.Contains("compared with the file before: 0 of"));
    }

    [Fact]
    public async Task An_article_about_the_past_is_marked_with_its_kind()
    {
        MakeWiki();

        await Update().RunAsync(CancellationToken.None);

        using var db = Open(SqliteOpenMode.ReadOnly);
        using var command = db.CreateCommand();
        command.CommandText = "SELECT group_concat(title || ': ' || past) FROM articles WHERE past IS NOT NULL";
        Assert.Equal("Siege of the castle: battle", command.ExecuteScalar());
    }

    private FameUpdate Update()
    {
        // The article at rank 10,000 must exist, so the made-up list of page views gets a small yardstick rank.
        var rules = FameFile.Load();
        rules = rules with { Yardstick = rules.Yardstick with { Rank = 1, Views = 1_000_000 } };
        var http = new HttpClient(new FakeHttpHandler(Answer));
        var facts = new WikidataFactsFile(new WikidataClient(http, (_, _) => Task.CompletedTask), Path.Combine(folder, "downloads", "facts.sqlite"), rules.WorldHeritage, reports.Add);
        return new FameUpdate(new PageViews(http, Path.Combine(folder, "downloads"), reports.Add), facts, rules, Wiki, checkPath: null, reports.Add);
    }

    private HttpResponseMessage Answer(HttpRequestMessage request, string body)
    {
        if (request.RequestUri!.ToString() == PageViews.Address)
        {
            var bytes = new MemoryStream();
            using (var zip = new GZipStream(bytes, CompressionMode.Compress, leaveOpen: true))
            using (var writer = new StreamWriter(zip))
            {
                writer.Write("Entity,QRank\nQ1,1000000\nQ2,900000\nQ3,800000\nQ4,30\nQ6,700000\nQ999,5\n");
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes.ToArray()) };
        }

        var question = Uri.UnescapeDataString(body);
        questions.Add(question);
        if (question.Contains("P279"))
        {
            return wikidataAnswersAboutKinds
                ? Json($$"""{"item":{"value":"{{Entity}}Q900001"},"value":{"value":"{{Entity}}Q23413"} }""")
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        }

        static string Row(string item, string property, string value) =>
            $$"""{"item":{"value":"{{Entity}}{{item}}"},"p":{"value":"http://www.wikidata.org/prop/direct/{{property}}"},"value":{"value":"{{value}}"} }""";
        return Json(string.Join(',',
            Row("Q1", "P31", Entity + "Q900001"), Row("Q2", "P31", Entity + "Q515"), Row("Q2", "P1082", "600000"), Row("Q2", "P1082", "700000"),
            Row("Q3", "P31", Entity + "Q4830453"), Row("Q6", "P31", Entity + "Q180684")));
    }

    private static HttpResponseMessage Json(string rows) =>
        new(HttpStatusCode.OK) { Content = new StringContent("{\"results\":{\"bindings\":[" + rows + "]}}") };

    private void MakeWiki()
    {
        using var db = Open(SqliteOpenMode.ReadWriteCreate);
        using var command = db.CreateCommand();
        command.CommandText = """
            CREATE TABLE articles (pageid INTEGER PRIMARY KEY, title TEXT, lat REAL, lon REAL, type TEXT, length INTEGER, languages INTEGER, lang TEXT, wikidata TEXT, description TEXT, year INTEGER);
            CREATE TABLE atlas_obscura (qid TEXT PRIMARY KEY, slug TEXT NOT NULL, lat REAL NOT NULL, lon REAL NOT NULL, label TEXT NOT NULL);
            INSERT INTO articles (title, lat, lon, type, wikidata) VALUES
              ('Castle', 52, 5, 'landmark', 'Q1'), ('Bigtown', 52, 5.1, 'city', 'Q2'), ('Bank', 52, 5.2, 'landmark', 'Q3'),
              ('Unread shed', 52, 5.3, 'building', 'Q4'), ('Unread hamlet', 52, 5.4, 'city', 'Q5');
            INSERT INTO articles (title, lat, lon, type, wikidata, lang, length, year) VALUES ('Siege of the castle', 52, 5, 'event', 'Q6', 'en', 9000, 1574);
            INSERT INTO atlas_obscura VALUES ('Q1', 'castle', 52, 5, 'Castle');
            """;
        command.ExecuteNonQuery();
    }

    private Dictionary<string, (string? Kind, double Score, string? Tours, int Ordinary)> Rows()
    {
        using var db = Open(SqliteOpenMode.ReadOnly);
        using var command = db.CreateCommand();
        command.CommandText = "SELECT title, kind, score, tours, ordinary_town FROM articles";
        using var row = command.ExecuteReader();
        var rows = new Dictionary<string, (string?, double, string?, int)>();
        while (row.Read())
        {
            rows[row.GetString(0)] = (row.IsDBNull(1) ? null : row.GetString(1), row.GetDouble(2), row.IsDBNull(3) ? null : row.GetString(3), row.GetInt32(4));
        }

        return rows;
    }

    private SqliteConnection Open(SqliteOpenMode mode)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Wiki, Mode = mode, Pooling = false }.ToString());
        db.Open();
        return db;
    }
}
