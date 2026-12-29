using System.Net;
using System.Text.Json.Nodes;
using FlightGuide.Serper;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Chat;

/// <summary>Web search, with a pretend server.</summary>
public class SerperTransportTests
{
    [Fact]
    public void The_question_goes_out_with_your_key_and_the_answer_comes_back_as_it_is()
    {
        HttpRequestMessage? sent = null;
        var server = new FakeHttpHandler((request, _) =>
        {
            sent = request;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"organic":[]}""") };
        });

        var answer = new SerperTransport(server).Search("my-key", "Kasteel \"de Haar\"");

        Assert.Equal("""{"organic":[]}""", answer);
        Assert.Equal("https://google.serper.dev/search", sent!.RequestUri!.ToString());
        Assert.Equal("my-key", sent.Headers.GetValues("X-API-KEY").Single());
        Assert.Equal("Kasteel \"de Haar\"", (string?)JsonNode.Parse(server.Bodies.Single())!["q"]);
    }

    [Fact]
    public void A_refusal_is_a_problem_and_not_an_answer()
    {
        var server = new FakeHttpHandler((_, _) => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("""{"message":"Unauthorized."}""") });

        var problem = Assert.Throws<HttpRequestException>(() => new SerperTransport(server).Search("wrong", "Lek"));

        Assert.Equal(HttpStatusCode.Forbidden, problem.StatusCode);
    }
}
