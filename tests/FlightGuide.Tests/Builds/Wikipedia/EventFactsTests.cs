using System.Net;
using FlightGuide.Builds;
using FlightGuide.Builds.Wikipedia;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Builds.Wikipedia;

public class EventFactsTests
{
    private const string Entity = "http://www.wikidata.org/entity/";

    /// <summary>One answer row of Wikidata: names and values, where a value starting with Q is a Wikidata item.</summary>
    private static string Row(params (string Name, string Value)[] fields) =>
        "{" + string.Join(",", fields.Select(field =>
            "\"" + field.Name + "\":{\"value\":\"" + (field.Value.StartsWith('Q') ? Entity + field.Value : field.Value) + "\"}")) + "}";

    private static HttpResponseMessage Answer(params string[] rows) =>
        new(HttpStatusCode.OK) { Content = new StringContent("{\"results\":{\"bindings\":[" + string.Join(",", rows) + "]}}") };

    private static bool AsksForBroaderTypes(string body) => Uri.UnescapeDataString(body).Contains("P279", StringComparison.Ordinal);

    private static EventFacts Asking(FakeHttpHandler handler) =>
        new(new WikidataClient(new HttpClient(handler), (_, _) => Task.CompletedTask), _ => { });

    [Fact]
    public async Task An_item_gets_its_own_types_and_every_broader_type_above_them()
    {
        // Q1 is an aircraft crash (Q3002150) and a shootdown (Q6539177); an aircraft crash is an aviation accident (Q744913), which is a disaster (Q3839081).
        var handler = new FakeHttpHandler((_, body) => AsksForBroaderTypes(body)
            ? Answer(Row(("type", "Q3002150"), ("parent", "Q744913")), Row(("type", "Q3002150"), ("parent", "Q3839081")))
            : Answer(Row(("item", "Q1"), ("type", "Q3002150")), Row(("item", "Q1"), ("type", "Q6539177")), Row(("item", "Q2"))));

        var found = await Asking(handler).OfAsync(["Q1", "Q2"], CancellationToken.None);

        Assert.Equal(new[] { "Q3002150", "Q3839081", "Q6539177", "Q744913" }, found.Types["Q1"].Order(StringComparer.Ordinal));
        Assert.False(found.Types.ContainsKey("Q2"));
        Assert.Equal(0, found.FailedRequests);
    }

    [Fact]
    public async Task The_year_is_the_earliest_date_even_for_an_item_without_a_type()
    {
        var handler = new FakeHttpHandler((_, body) => AsksForBroaderTypes(body)
            ? Answer()
            : Answer(
                Row(("item", "Q1"), ("type", "Q178561"), ("when", "1944-09-17T00:00:00Z")),
                Row(("item", "Q1"), ("type", "Q178561"), ("when", "1944-09-25T00:00:00Z")),
                Row(("item", "Q2"), ("when", "-0490-09-12T00:00:00Z"))));

        var found = await Asking(handler).OfAsync(["Q1", "Q2"], CancellationToken.None);

        Assert.Equal(1944, found.Years["Q1"]);
        Assert.Equal(-490, found.Years["Q2"]);
        Assert.False(found.Types.ContainsKey("Q2"));
    }

    [Theory]
    [InlineData("1944-09-17T00:00:00Z", 1944)]
    [InlineData("+2021-07-23T00:00:00Z", 2021)]
    [InlineData("-0490-09-12T00:00:00Z", -490)]
    public void A_year_is_read_from_a_wikidata_date(string date, int year)
    {
        Assert.Equal(year, WikidataClient.YearOf(date));
    }

    [Fact]
    public void A_text_without_a_year_has_none()
    {
        Assert.Null(WikidataClient.YearOf("not a date"));
        Assert.Null(WikidataClient.YearOf(null));
    }

    [Fact]
    public async Task Many_items_go_in_a_few_requests_and_shared_types_are_asked_about_once()
    {
        var handler = new FakeHttpHandler((_, body) => AsksForBroaderTypes(body)
            ? Answer()
            : Answer(Row(("item", "Q1"), ("type", "Q178561")), Row(("item", "Q2"), ("type", "Q178561"))));
        var numbers = Enumerable.Range(1, 1001).Select(number => $"Q{number}");

        await Asking(handler).OfAsync(numbers, CancellationToken.None);

        Assert.Equal(3, handler.Bodies.Count(body => !AsksForBroaderTypes(body)));     // 500 + 500 + 1
        Assert.Equal(1, handler.Bodies.Count(AsksForBroaderTypes));                    // one type, asked about once
    }

    [Fact]
    public async Task The_question_declares_the_wikidata_prefixes_the_new_query_service_needs()
    {
        var handler = new FakeHttpHandler((_, _) => Answer());

        await Asking(handler).OfAsync(["Q1"], CancellationToken.None);

        var body = Uri.UnescapeDataString(handler.Bodies.Single());
        Assert.Contains("PREFIX wd: <http://www.wikidata.org/entity/>", body);
        Assert.Contains("PREFIX wdt: <http://www.wikidata.org/prop/direct/>", body);
    }

    [Fact]
    public async Task A_busy_answer_is_tried_again()
    {
        var asked = 0;
        var handler = new FakeHttpHandler((_, body) => AsksForBroaderTypes(body)
            ? Answer()
            : ++asked == 1 ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : Answer(Row(("item", "Q1"), ("type", "Q178561"))));

        var found = await Asking(handler).OfAsync(["Q1"], CancellationToken.None);

        Assert.Contains("Q178561", found.Types["Q1"]);
        Assert.Equal(0, found.FailedRequests);
    }

    [Fact]
    public async Task A_request_that_keeps_failing_is_counted_and_the_rest_goes_on()
    {
        var handler = new FakeHttpHandler((_, _) => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var found = await Asking(handler).OfAsync(["Q1"], CancellationToken.None);

        Assert.Empty(found.Types);
        Assert.Equal(1, found.FailedRequests);
        Assert.Equal(4, handler.Bodies.Count);
    }

    [Fact]
    public async Task Only_wikidata_numbers_go_into_the_question()
    {
        var handler = new FakeHttpHandler((_, _) => Answer());

        await Asking(handler).OfAsync(["Q1", "x'} DROP", "Q2"], CancellationToken.None);

        var body = Uri.UnescapeDataString(handler.Bodies.Single());
        Assert.DoesNotContain("DROP", body);
        Assert.Contains("wd:Q1 wd:Q2", body);
    }
}
