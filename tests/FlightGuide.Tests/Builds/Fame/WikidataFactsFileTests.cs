using System.Net;
using FlightGuide.Builds;
using FlightGuide.Builds.Fame;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Builds.Fame;

/// <summary>Many items are asked to the fast server first, and to Wikidata itself when that one does not answer.</summary>
public sealed class WikidataFactsFileTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-facts-").FullName;
    private readonly List<string> asked = [];                                           // the server of each request
    private Func<HttpResponseMessage> fast = Answer;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private static HttpResponseMessage Answer() => new(HttpStatusCode.OK)
    {
        Content = new StringContent("""{"results":{"bindings":[{"item":{"value":"http://www.wikidata.org/entity/Q1"},"p":{"value":"http://www.wikidata.org/prop/direct/P31"},"value":{"value":"http://www.wikidata.org/entity/Q23413"}}]}}"""),
    };

    private async Task<(IReadOnlyDictionary<string, WikidataItem> Items, int Missing)> Ask(int howMany)
    {
        var http = new HttpClient(new FakeHttpHandler((request, _) =>
        {
            asked.Add(request.RequestUri!.Host);
            return request.RequestUri.ToString() == WikidataClient.FastEndpoint ? fast() : Answer();
        }));
        var facts = new WikidataFactsFile(new WikidataClient(http, (_, _) => Task.CompletedTask), Path.Combine(folder, "facts.sqlite"), "Q9259", _ => { });
        return await facts.ItemsAsync([.. Enumerable.Range(1, howMany).Select(i => $"Q{i}")], CancellationToken.None);
    }

    [Fact]
    public async Task Many_items_go_to_the_fast_server_in_one_request()
    {
        var (items, missing) = await Ask(1200);

        Assert.Equal(["qlever.dev"], asked);
        Assert.Equal((1200, 0), (items.Count, missing));
        Assert.Equal(["Q23413"], items["Q1"].Kinds);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "")]
    [InlineData(HttpStatusCode.OK, """{"results":{"bindings":[]}}""")]
    [InlineData(HttpStatusCode.OK, "<html>")]
    public async Task Without_an_answer_it_asks_wikidata_itself(HttpStatusCode status, string body)
    {
        fast = () => new HttpResponseMessage(status) { Content = new StringContent(body) };

        var (items, missing) = await Ask(1200);

        Assert.Equal(status == HttpStatusCode.TooManyRequests ? 5 : 1, asked.Count(host => host == "qlever.dev"));        // a limit is waited out
        Assert.Equal(3, asked.Count(host => host == "query-next.wikidata.org"));
        Assert.Equal((1200, 0), (items.Count, missing));
    }

    [Fact]
    public async Task The_shipped_answers_start_a_new_file_and_leave_an_existing_one_alone()
    {
        var path = Path.Combine(folder, "downloads", "facts.sqlite");
        WikidataFactsFile.StartFrom(WikidataFactsFile.Shipped(), path);
        var http = new HttpClient(new FakeHttpHandler((_, _) => throw new InvalidOperationException("should not ask")));
        var facts = new WikidataFactsFile(new WikidataClient(http, (_, _) => Task.CompletedTask), path, "Q9259", _ => { });

        var (items, missing) = await facts.ItemsAsync(["Q64"], CancellationToken.None);          // Berlin

        Assert.Equal(0, missing);
        Assert.True(items["Q64"].Population > 3_000_000);

        File.WriteAllText(Path.Combine(folder, "mine"), "mine");
        WikidataFactsFile.StartFrom(WikidataFactsFile.Shipped(), Path.Combine(folder, "mine"));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(folder, "mine")));
    }

    [Fact]
    public async Task A_few_items_go_straight_to_wikidata()
    {
        await Ask(500);

        Assert.Equal(["query-next.wikidata.org"], asked);
    }
}
