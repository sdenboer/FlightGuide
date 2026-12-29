using System.Net;
using System.Net.Http.Headers;
using FlightGuide.Articles;
using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Data;

/// <summary>The main picture of an article: asked from Wikipedia (a pretend one), with its credit, and kept on the disk.</summary>
public sealed class WikipediaPicturesTests : IDisposable
{
    private const double SecondsPerDay = 24 * 60 * 60;
    private const string ByJane = """{"Artist":{"value":"Jane Doe"},"LicenseShortName":{"value":"CC BY-SA 4.0"},"AttributionRequired":{"value":"true"}}""";

    private static readonly ArticleTitle DomTower = new("en", "Dom Tower");
    private static readonly byte[] Image = [1, 2, 3];

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-pictures-");
    private readonly FakeClock clock = new();
    private readonly List<Uri> asked = [];

    // What Wikipedia answers to the three questions: which file, who made it, and the image itself.
    private string page = """{"title":"Dom Tower","pageimage":"Dom.jpg"}""";
    private string metadata = ByJane;
    private Func<HttpResponseMessage> image = () => Picture(Image, "image/jpeg");

    private WikipediaArticles Articles() => new(folder.FullName, clock, new FakeHttpHandler((request, _) =>
    {
        asked.Add(request.RequestUri!);
        return request.RequestUri!.Query switch
        {
            var query when query.Contains("prop=pageimages") => Json($$$"""{"query":{"pages":[{{{page}}}]}}"""),
            var query when query.Contains("prop=imageinfo") => Json(
                $$$"""{"query":{"pages":[{"imageinfo":[{"thumburl":"https://thumb.wikimedia.org/500px-Dom.jpg","extmetadata":{{{metadata}}}}]}]}}"""),
            var query when query.Contains("prop=extracts") => Json("""{"query":{"pages":[{"title":"Dom Tower","extract":"A tower."}]}}"""),
            _ => image(),
        };
    }));

    private static HttpResponseMessage Json(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text) };

    private static HttpResponseMessage Picture(byte[] bytes, string type)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(type);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void A_picture_comes_with_its_credit()
    {
        var picture = Articles().Picture(DomTower);

        Assert.Equal(new ArticlePicture("data:image/jpeg;base64,AQID", "Photo: Jane Doe, CC BY-SA 4.0"), picture);
        Assert.Equal(["en.wikipedia.org", "en.wikipedia.org", "thumb.wikimedia.org"], asked.Select(address => address.Host));
        Assert.Contains("pilicense=free", asked[0].Query);
        Assert.Contains("iiurlwidth=500", asked[1].Query);
        Assert.Contains("titles=File%3ADom.jpg", asked[1].Query);
    }

    [Theory]
    [InlineData("""<a href=\"//x\">Jane &amp; Co</a>\n<b>Doe</b>""", "Photo: Jane & Co Doe, CC BY-SA 4.0")]
    [InlineData("""<bdi>Unknown author</bdi><span style=\"display: none;\">Unknown author</span>""", "Photo: Unknown author, CC BY-SA 4.0")]
    [InlineData("A maker with a very long story about cameras, lenses, travels and the weather",
        "Photo: A maker with a very long story about cameras, lenses, travel…, CC BY-SA 4.0")]
    public void The_maker_is_short_plain_text(string html, string expected)
    {
        metadata = ByJane.Replace("Jane Doe", html);

        Assert.Equal(expected, Articles().Picture(DomTower)!.Credit);
    }

    [Fact]
    public void In_the_public_domain_the_maker_may_be_unknown()
    {
        metadata = """{"LicenseShortName":{"value":"Public domain"},"AttributionRequired":{"value":"false"}}""";

        Assert.Equal("Photo: Public domain", Articles().Picture(DomTower)!.Credit);
    }

    [Theory]
    [InlineData("""{"LicenseShortName":{"value":"CC BY 4.0"},"AttributionRequired":{"value":"true"}}""")]
    [InlineData("""{"LicenseShortName":{"value":"CC BY 4.0"}}""")]
    [InlineData("""{"Artist":{"value":"Jane Doe"}}""")]
    [InlineData("null")]
    public void Without_the_credit_it_needs_a_picture_is_not_shown_or_downloaded(string known)
    {
        metadata = known;

        Assert.Null(Articles().Picture(DomTower));
        Assert.DoesNotContain(asked, address => address.Host == "thumb.wikimedia.org");
    }

    [Theory]
    [InlineData("""{"title":"Dom Tower"}""")]
    [InlineData("""{"title":"Dom Tower","missing":true}""")]
    public void An_article_without_a_free_picture_is_remembered(string answer)
    {
        page = answer;

        Assert.Null(Articles().Picture(DomTower));
        Assert.Null(Articles().Picture(DomTower));

        Assert.Single(asked);
    }

    [Theory]
    [InlineData("image/webp", 3)]
    [InlineData("text/html", 3)]
    [InlineData("image/jpeg", 2_000_001)]
    public void Something_the_panel_cannot_show_is_no_picture(string type, int size)
    {
        image = () => Picture(new byte[size], type);

        Assert.Null(Articles().Picture(DomTower));
    }

    [Fact]
    public void A_picture_is_kept_for_a_year_next_to_the_text()
    {
        Articles().FetchWithHistory(DomTower);
        var picture = Articles().Picture(DomTower);
        asked.Clear();

        Assert.Equal(picture, Articles().Picture(DomTower));
        Assert.Equal("A tower.", Articles().Saved(DomTower)!.Introduction);
        Assert.Empty(asked);

        clock.Advance(366 * SecondsPerDay);
        Articles().Picture(DomTower);
        Assert.Equal(3, asked.Count);
    }

    [Fact]
    public void A_damaged_file_is_fetched_again()
    {
        Articles().Picture(DomTower);
        File.WriteAllText(Assert.Single(folder.EnumerateFiles("*", SearchOption.AllDirectories)).FullName, "{\"Title\":\"Dom");

        Assert.NotNull(Articles().Picture(DomTower));
    }

    [Fact]
    public void Too_many_requests_says_how_long_to_wait_and_nothing_is_remembered()
    {
        image = () =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(51));
            return response;
        };

        var problem = Assert.Throws<ArticlesNotAvailableException>(() => Articles().Picture(DomTower));

        Assert.Equal(TimeSpan.FromSeconds(51), problem.AskAgainAfter);
        Assert.Empty(folder.EnumerateFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public void A_time_out_is_said_in_the_apps_own_words()
    {
        image = () => throw new TaskCanceledException();

        Assert.Throws<ArticlesNotAvailableException>(() => Articles().Picture(DomTower));
    }

    [Fact]
    public void Removing_the_saved_articles_removes_the_pictures_and_their_size_counts()
    {
        var articles = Articles();
        articles.FetchWithHistory(DomTower);
        articles.Picture(DomTower);
        var sizeOnDisk = folder.EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length);
        Assert.Equal(new SavedArticles(1, sizeOnDisk), articles.AllSaved());

        articles.RemoveSaved();

        Assert.Empty(folder.EnumerateFiles("*", SearchOption.AllDirectories));
    }
}
