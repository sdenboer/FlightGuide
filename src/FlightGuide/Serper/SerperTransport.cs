using System.Text;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Serper;

/// <summary>Google search through Serper: the question goes out, the answer comes back as JSON text.</summary>
internal sealed class SerperTransport(HttpMessageHandler? handler = null) : IWebSearchTransport
{
    private const string Url = "https://google.serper.dev/search";
    private const int ResultsAsked = 5;

    private readonly HttpClient http = Client(handler);

    private static HttpClient Client(HttpMessageHandler? handler)
    {
        var client = handler is null ? new HttpClient() : new HttpClient(handler);
        client.Timeout = TimeSpan.FromSeconds(10);
        return client;
    }

    public string Search(string apiKey, string query)
    {
        var body = System.Text.Json.JsonSerializer.Serialize(new { q = query, num = ResultsAsked });
        using var request = new HttpRequestMessage(HttpMethod.Post, Url) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.Add("X-API-KEY", apiKey);
        using var response = http.Send(request);
        response.EnsureSuccessStatusCode();
        using var reader = new StreamReader(response.Content.ReadAsStream());
        return reader.ReadToEnd();
    }
}
