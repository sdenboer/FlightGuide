using System.Net;
using FlightGuide.Builds;
using FlightGuide.Builds.Wikipedia;
using FlightGuide.Tests.Fakes;
using Microsoft.Data.Sqlite;

namespace FlightGuide.Tests.Builds.Wikipedia;

/// <summary>The whole Wikipedia build, on tiny made-up dumps that are "already downloaded" and a made-up Wikidata.</summary>
public sealed class WikipediaBuildTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-wiki-").FullName;
    private readonly string downloads;

    public WikipediaBuildTests()
    {
        downloads = Path.Combine(folder, "downloads");
        Directory.CreateDirectory(downloads);
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private string Output => Path.Combine(folder, "wiki.sqlite");

    private void Dumps(string language, string[] locations, string[] pages, string[] numbers, string[] links)
    {
        string[] geoColumns = ["gt_id", "gt_page_id", "gt_globe", "gt_primary", "gt_lat", "gt_lon", "gt_type"];
        string[] pageColumns = ["page_id", "page_namespace", "page_title", "page_is_redirect", "page_len"];
        DumpFiles.Write(Path.Combine(downloads, $"{language}wiki-latest-geo_tags.sql.gz"), "geo_tags", geoColumns, locations);
        DumpFiles.Write(Path.Combine(downloads, $"{language}wiki-latest-page.sql.gz"), "page", pageColumns, pages);
        DumpFiles.Write(Path.Combine(downloads, $"{language}wiki-latest-page_props.sql.gz"), "page_props", ["pp_page", "pp_propname", "pp_value", "pp_sortkey"], numbers);
        DumpFiles.Write(Path.Combine(downloads, $"{language}wiki-latest-langlinks.sql.gz"), "langlinks", ["ll_from", "ll_lang", "ll_title"], links);
    }

    private Task BuildAsync(HttpClient wikidata, params string[] languages)
    {
        var offline = new HttpClient(new FakeHttpHandler((_, _) => throw new InvalidOperationException("The dumps are already there: nothing should be downloaded.")));
        var client = new WikidataClient(wikidata, (_, _) => Task.CompletedTask);
        var build = new WikipediaBuild(
            new DumpDownloads(offline, downloads, _ => { }), new EventFacts(client, _ => { }), new AtlasObscuraQuery(client, _ => { }), Output, languages, _ => { });
        return build.RunAsync(CancellationToken.None);
    }

    /// <summary>
    /// Q100 is a battle (Q178561) of 1813; a battle is an occurrence (Q1190554). On Atlas Obscura: the castle (Q10), the
    /// Grasberg mine (no article here), and Q5 (no position).
    /// </summary>
    private static HttpClient Wikidata() => new(new FakeHttpHandler((_, body) => new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new StringContent(Uri.UnescapeDataString(body).Contains("P7772", StringComparison.Ordinal)
            ? """{"results":{"bindings":[{"item":{"value":"http://www.wikidata.org/entity/Q10"},"slug":{"value":"castle-in-utrecht"},"where":{"value":"Point(5.0 52.0)"}},{"item":{"value":"http://www.wikidata.org/entity/Q119297"},"slug":{"value":"grasberg-mine"},"where":{"value":"Point(137.1167 -4.0583)"},"en":{"value":"Grasberg mine"}},{"item":{"value":"http://www.wikidata.org/entity/Q5"},"slug":{"value":"nowhere"}}]}}"""
            : Uri.UnescapeDataString(body).Contains("P279", StringComparison.Ordinal)
            ? """{"results":{"bindings":[{"type":{"value":"http://www.wikidata.org/entity/Q178561"},"parent":{"value":"http://www.wikidata.org/entity/Q1190554"}}]}}"""
            : """{"results":{"bindings":[{"item":{"value":"http://www.wikidata.org/entity/Q100"},"type":{"value":"http://www.wikidata.org/entity/Q178561"},"when":{"value":"1813-11-30T00:00:00Z"}}]}}"""),
    }));

    /// <summary>The types the build stored for a Wikidata number.</summary>
    private List<string> TypesOf(string wikidata)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Output, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT type FROM types WHERE wikidata = $wikidata ORDER BY type";
        command.Parameters.AddWithValue("$wikidata", wikidata);
        using var rows = command.ExecuteReader();
        var found = new List<string>();
        while (rows.Read())
        {
            found.Add(rows.GetString(0));
        }

        return found;
    }

    private List<(string Title, int Languages, int Length, string Type, string Language, string? Wikidata, string? Description, int? Year)> Articles()
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Output, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT title, languages, length, type, lang, wikidata, description, year FROM articles ORDER BY title";
        using var rows = command.ExecuteReader();
        var found = new List<(string, int, int, string, string, string?, string?, int?)>();
        while (rows.Read())
        {
            found.Add((rows.GetString(0), rows.GetInt32(1), rows.GetInt32(2), rows.GetString(3), rows.GetString(4),
                rows.IsDBNull(5) ? null : rows.GetString(5), rows.IsDBNull(6) ? null : rows.GetString(6),
                rows.IsDBNull(7) ? null : rows.GetInt32(7)));
        }

        return found;
    }

    private void TwoLanguages()
    {
        Dumps(
            "en",
            ["(1,10,'earth',1,52.0,5.0,'landmark')", "(2,11,'earth',1,52.1,5.1,'event')", "(3,12,'earth',1,52.2,5.2,'')"],
            ["(10,0,'Castle',0,5000)", "(11,0,'Some_Battle',0,9000)", "(12,0,'Plain',0,100)"],
            ["(10,'wikibase_item','Q10',NULL)", "(10,'wikibase-shortdesc','Castle in Utrecht',NULL)", "(11,'wikibase_item','Q100',NULL)"],
            ["(10,'de','Burg')", "(10,'nl','Kasteel')", "(11,'de','Schlacht')"]);
        Dumps(
            "nl",
            ["(1,20,'earth',1,52.0,5.0,'')"],
            ["(20,0,'Kasteel',0,8000)"],
            ["(20,'wikibase_item','Q10',NULL)", "(20,'wikibase-shortdesc','Kasteel in Utrecht',NULL)"],
            ["(20,'en','Castle')", "(20,'de','Burg')", "(20,'fr','Chateau')"]);
    }

    [Fact]
    public async Task The_same_place_in_two_languages_is_one_article_with_the_best_numbers()
    {
        TwoLanguages();

        await BuildAsync(Wikidata(), "en", "nl");

        var castle = Articles().Single(article => article.Title == "Castle");
        Assert.Equal(("Q10", "en", "landmark", 8000, 4), (castle.Wikidata, castle.Language, castle.Type, castle.Length, castle.Languages));
        Assert.Equal(["Castle", "Plain", "Some Battle"], Articles().Select(article => article.Title));
    }

    [Fact]
    public async Task An_english_article_without_its_own_position_still_gives_the_name()
    {
        Dumps(
            "en",
            ["(1,10,'earth',0,51.92,4.49,'')", "(2,11,'earth',1,52.0,5.0,'')"],
            ["(10,0,'Market_Hall_(Rotterdam)',0,5000)", "(11,0,'Castle',0,100)"],
            ["(10,'wikibase_item','Q20',NULL)", "(11,'wikibase_item','Q10',NULL)"],
            []);
        Dumps(
            "de",
            ["(1,30,'earth',1,51.92,4.49,'building')", "(2,31,'earth',1,51.9,4.4,'')"],
            ["(30,0,'Markthalle_(Rotterdam)',0,8000)", "(31,0,'Kleiner_Turm',0,300)"],
            ["(30,'wikibase_item','Q20',NULL)", "(31,'wikibase_item','Q30',NULL)"],
            ["(30,'en','Market Hall (Rotterdam)')", "(30,'nl','Markthal')", "(31,'nl','Kleine toren')"]);

        await BuildAsync(Wikidata(), "en", "de");

        Assert.Equal(
            [("Castle", "en", "Q10"), ("Kleiner Turm", "de", "Q30"), ("Market Hall (Rotterdam)", "en", "Q20")],
            Articles().Select(article => (article.Title, article.Language, article.Wikidata!)));
        Assert.Equal(3, Articles().Single(article => article.Wikidata == "Q20").Languages);
    }

    [Fact]
    public async Task The_description_is_the_one_of_the_first_language_that_has_it()
    {
        TwoLanguages();

        await BuildAsync(Wikidata(), "en", "nl");

        Assert.Equal("Castle in Utrecht", Articles().Single(article => article.Title == "Castle").Description);
        Assert.Null(Articles().Single(article => article.Title == "Plain").Description);
    }

    [Fact]
    public async Task An_article_without_a_wikidata_number_still_counts_itself()
    {
        TwoLanguages();

        await BuildAsync(Wikidata(), "en", "nl");

        var plain = Articles().Single(article => article.Title == "Plain");
        Assert.Null(plain.Wikidata);
        Assert.Equal((1, ""), (plain.Languages, plain.Type));
    }

    [Fact]
    public async Task Events_get_their_types_and_year_from_wikidata()
    {
        TwoLanguages();

        await BuildAsync(Wikidata(), "en", "nl");

        var battle = Articles().Single(article => article.Title == "Some Battle");
        Assert.Equal(("event", "Q100", 2, 1813), (battle.Type, battle.Wikidata, battle.Languages, battle.Year));
        Assert.Equal(new[] { "Q1190554", "Q178561" }, TypesOf("Q100"));
        var castle = Articles().Single(article => article.Title == "Castle");
        Assert.Empty(TypesOf(castle.Wikidata ?? ""));
    }

    [Fact]
    public async Task A_well_known_place_with_a_broad_label_gets_its_types_too_but_no_year()
    {
        const int WellKnownFromLanguages = 30;
        IEnumerable<string> Links(int page, int otherLanguages) => Enumerable.Range(1, otherLanguages).Select(i => $"({page},'x{i}','Name')");
        Dumps(
            "en",
            ["(1,10,'earth',1,48.2,-16.2,'landmark')", "(2,11,'earth',1,52.0,5.0,'landmark')", "(3,12,'earth',1,52.1,5.1,'city')"],
            ["(10,0,'Bismarck',0,5000)", "(11,0,'Little_Wreck',0,100)", "(12,0,'Big_City',0,9000)"],
            ["(10,'wikibase_item','Q10',NULL)", "(11,'wikibase_item','Q11',NULL)", "(12,'wikibase_item','Q12',NULL)"],
            [.. Links(10, WellKnownFromLanguages - 1), .. Links(11, WellKnownFromLanguages - 2), .. Links(12, WellKnownFromLanguages)]);
        var handler = new FakeHttpHandler((_, body) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(Uri.UnescapeDataString(body).Contains("P31 ", StringComparison.Ordinal)
                ? """{"results":{"bindings":[{"item":{"value":"http://www.wikidata.org/entity/Q10"},"type":{"value":"http://www.wikidata.org/entity/Q852190"},"when":{"value":"1941-05-27T00:00:00Z"}}]}}"""
                : """{"results":{"bindings":[]}}"""),
        });

        await BuildAsync(new HttpClient(handler), "en");

        Assert.Equal(["Q852190"], TypesOf("Q10"));
        Assert.Null(Articles().Single(article => article.Title == "Bismarck").Year);
        var asked = Uri.UnescapeDataString(handler.Bodies[0]);
        Assert.Contains("wd:Q10 ", asked);
        Assert.DoesNotContain("wd:Q11", asked);                            // in one Wikipedia too few
        Assert.DoesNotContain("wd:Q12", asked);                            // "city" says enough
    }

    [Fact]
    public async Task Without_wikidata_the_build_still_works_and_the_events_have_no_types()
    {
        TwoLanguages();
        var down = new HttpClient(new FakeHttpHandler((_, _) => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        await BuildAsync(down, "en", "nl");

        Assert.Empty(TypesOf("Q100"));
    }

    [Fact]
    public async Task Only_places_on_atlas_obscura_that_are_an_article_are_stored()
    {
        TwoLanguages();

        await BuildAsync(Wikidata(), "en", "nl");

        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Output, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT qid || ' ' || slug FROM atlas_obscura ORDER BY qid";
        using var rows = command.ExecuteReader();
        var stored = new List<string>();
        while (rows.Read())
        {
            stored.Add(rows.GetString(0));
        }

        Assert.Equal(["Q10 castle-in-utrecht"], stored);                   // the Grasberg mine has no article here, Q5 no position
    }

    [Fact]
    public async Task Dumps_without_locations_leave_the_old_file_alone()
    {
        Dumps("en", ["(1,10,'moon',1,1.0,1.0,'')"], ["(10,0,'Moon_place',0,1)"], [], []);
        File.WriteAllText(Output, "the old file");

        await Assert.ThrowsAsync<InvalidOperationException>(() => BuildAsync(Wikidata(), "en"));

        Assert.Equal("the old file", File.ReadAllText(Output));
    }
}
