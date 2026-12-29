using System.Net;
using System.Net.Http.Headers;
using FlightGuide.Articles;
using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Data;

/// <summary>Asking Wikipedia for articles (a pretend one) and keeping them on the disk.</summary>
public sealed class WikipediaArticlesTests : IDisposable
{
    private const double SecondsPerDay = 24 * 60 * 60;

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-articles-");
    private readonly FakeClock clock = new();
    private readonly List<HttpRequestMessage> asked = [];
    private Func<HttpResponseMessage> answer = () => Json("{}");

    private WikipediaArticles Articles() => new(folder.FullName, clock, new FakeHttpHandler((request, _) =>
    {
        asked.Add(request);
        return answer();
    }));

    private static HttpResponseMessage Json(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text) };

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void Introductions_come_in_one_request_that_says_who_is_asking()
    {
        answer = () => Json("""{"query":{"pages":[{"title":"Utrecht","extract":"A city."},{"title":"Zeist","extract":"A town."}]}}""");

        var texts = Articles().FetchIntroductions("en", ["Utrecht", "Zeist"]);

        Assert.Equal(["A city.", "A town."], texts.Values.Select(text => text.Introduction));
        var request = Assert.Single(asked);
        Assert.Equal("en.wikipedia.org", request.RequestUri!.Host);
        Assert.Contains("exintro=1", request.RequestUri.Query);
        Assert.Contains("titles=Utrecht%7CZeist", request.RequestUri.Query);
        Assert.Equal($"FlightGuide/{AppVersion.Number} (https://github.com/sdenboer/FlightGuide)", request.Headers.UserAgent.ToString());
    }

    [Fact]
    public void A_title_that_is_sent_on_still_gets_its_text()
    {
        answer = () => Json("""
            {"query":{"normalized":[{"from":"dom_church","to":"Dom church"}],"redirects":[{"from":"Dom church","to":"St. Martin's Cathedral"}],
             "pages":[{"title":"St. Martin's Cathedral","extract":"A church."}]}}
            """);

        var texts = Articles().FetchIntroductions("en", ["dom_church"]);

        Assert.Equal("A church.", texts[new ArticleTitle("en", "dom_church")].Introduction);
    }

    [Fact]
    public void A_missing_article_is_empty_and_one_that_did_not_fit_is_left_out()
    {
        answer = () => Json("""{"query":{"pages":[{"title":"Gone","missing":true}]}}""");
        Assert.Equal("", Articles().FetchIntroductions("en", ["Gone"]).Values.Single().Introduction);

        answer = () => Json("""{"continue":{"excontinue":1},"query":{"pages":[{"title":"Here","extract":"Text."},{"title":"Later"}]}}""");
        Assert.Equal(["Here"], Articles().FetchIntroductions("en", ["Here", "Later"]).Keys.Select(article => article.Title));
    }

    [Fact]
    public void A_text_is_kept_on_the_disk_for_a_year()
    {
        answer = () => Json("""{"query":{"pages":[{"title":"What? A/B","extract":"Intro.\n\n== History ==\nOld."}]}}""");
        var article = new ArticleTitle("en", "What? A/B");                    // with signs that Windows does not allow in a file name
        Assert.Null(Articles().Saved(article));

        Articles().FetchWithHistory(article);

        Assert.Equal("Intro.\nHistory: Old.", Articles().Saved(article)!.ForTheGuide());
        Assert.Null(Articles().Saved(new ArticleTitle("nl", "What? A/B")));
        Assert.Null(Articles().Saved(new ArticleTitle("en", "What? a/b")));   // the same file for Windows, another article for Wikipedia
        clock.Advance(366 * SecondsPerDay);
        Assert.Null(Articles().Saved(article));
    }

    [Fact]
    public void The_whole_article_has_every_section_and_is_not_saved()
    {
        answer = () => Json("""
            {"query":{"redirects":[{"from":"Dom church","to":"St. Martin's Cathedral"}],
             "pages":[{"title":"St. Martin's Cathedral","extract":"Intro.\n\n== History ==\nOld.\n\n== Bells ==\nLoud."}]}}
            """);
        var article = new ArticleTitle("en", "Dom church");

        Assert.Equal(["Intro.", "Old.", "Loud."], Articles().FetchEverySection(article).Select(section => section.Text));
        Assert.Null(Articles().Saved(article));

        answer = () => Json("""{"query":{"pages":[{"title":"Gone","missing":true}]}}""");
        Assert.Empty(Articles().FetchEverySection(new ArticleTitle("en", "Gone")));
    }

    [Fact]
    public void Removing_the_saved_texts_keeps_other_files_and_new_ones_can_be_saved()
    {
        answer = () => Json("""{"query":{"pages":[{"title":"Utrecht","extract":"A city."}]}}""");
        var articles = Articles();
        articles.FetchIntroductions("en", ["Utrecht"]);
        articles.FetchIntroductions("nl", ["Utrecht"]);
        var halfWritten = Path.Combine(folder.FullName, "en", "Zeist.json.part");
        string[] others = [Path.Combine(folder.FullName, "settings.json"), Path.Combine(folder.FullName, "en", "notes.txt")];
        File.WriteAllText(halfWritten, "{");
        Array.ForEach(others, file => File.WriteAllText(file, "mine"));
        var sizeOnDisk = folder.EnumerateFiles("Utrecht.json", SearchOption.AllDirectories).Sum(file => file.Length);
        Assert.Equal(new SavedArticles(2, sizeOnDisk), articles.AllSaved());

        articles.RemoveSaved();

        Assert.Equal(0, articles.AllSaved().Count);
        Assert.Null(articles.Saved(new ArticleTitle("en", "Utrecht")));
        Assert.False(File.Exists(halfWritten));
        Assert.All(others, file => Assert.True(File.Exists(file)));
        articles.FetchIntroductions("en", ["Utrecht"]);
        Assert.Equal(1, articles.AllSaved().Count);
    }

    [Fact]
    public async Task Removing_while_the_background_saves_goes_well()
    {
        answer = () => Json("""{"query":{"pages":[{"title":"Utrecht","extract":"A city."}]}}""");
        var articles = Articles();
        var saving = Task.Run(() =>
        {
            for (var i = 0; i < 100; i++)
            {
                articles.FetchIntroductions("en", ["Utrecht"]);
            }
        });

        while (!saving.IsCompleted)
        {
            articles.RemoveSaved();
        }

        await saving;
    }

    [Fact]
    public void Without_a_folder_there_is_nothing_saved_and_nothing_to_remove()
    {
        var articles = new WikipediaArticles(Path.Combine(folder.FullName, "not-there"), clock);

        articles.RemoveSaved();

        Assert.Equal(0, articles.AllSaved().Count);
    }

    [Fact]
    public void A_damaged_file_counts_as_not_saved()
    {
        Directory.CreateDirectory(Path.Combine(folder.FullName, "en"));
        File.WriteAllText(Path.Combine(folder.FullName, "en", "Utrecht.json"), "{\"Title\":\"Utr");

        Assert.Null(Articles().Saved(new ArticleTitle("en", "Utrecht")));
    }

    [Fact]
    public void Too_many_requests_says_how_long_to_wait()
    {
        answer = () =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(51));
            return response;
        };

        var problem = Assert.Throws<ArticlesNotAvailableException>(() => Articles().FetchIntroductions("en", ["Utrecht"]));

        Assert.Equal(TimeSpan.FromSeconds(51), problem.AskAgainAfter);
        Assert.Empty(folder.EnumerateFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Offline_is_said_in_the_apps_own_words()
    {
        answer = () => throw new HttpRequestException("No such host is known.");

        var problem = Assert.Throws<ArticlesNotAvailableException>(() => Articles().FetchWithHistory(new ArticleTitle("en", "Utrecht")));

        Assert.Null(problem.AskAgainAfter);
    }
}
