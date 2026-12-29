using System.Net;
using System.Text;
using System.Text.Json;

namespace FlightGuide.Builds;

/// <summary>
/// Asks questions to Wikidata, the public knowledge base behind Wikipedia, and reads its answers. An answer is rows of names and
/// values; null means there was no answer.
/// </summary>
/// <param name="wait">How to wait: only a test does it another way.</param>
/// <param name="report">Hears why there is no answer (yet).</param>
internal sealed class WikidataClient(HttpClient http, Func<TimeSpan, CancellationToken, Task>? wait = null, Action<string>? report = null)
{
    /// <summary>How many items go in one question.</summary>
    public const int BatchSize = 500;
    public const int FastBatchSize = 40_000;

    /// <summary>
    /// QLever, a much faster server with its own live copy of Wikidata (University of Freiburg). It takes tens of thousands of items in
    /// one request, but allows each user only so much per hour, so <see cref="Endpoint"/> stays the fallback.
    /// </summary>
    public const string FastEndpoint = "https://qlever.dev/api/wikidata";

    /// <summary>Wikidata's query service. It moved here from query.wikidata.org, which is going to redirect.</summary>
    private const string Endpoint = "https://query-next.wikidata.org/sparql";

    private const string Prefixes = "PREFIX wd: <http://www.wikidata.org/entity/> PREFIX wdt: <http://www.wikidata.org/prop/direct/> ";
    private const int Tries = 4;

    /// <summary>It allows about half a minute of its time per minute, so a refused request is asked again after 10, 20, 30 and 40 seconds.</summary>
    private const int FastTries = 5;

    private static readonly TimeSpan FirstPause = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Rest = TimeSpan.FromSeconds(1);

    private readonly Func<TimeSpan, CancellationToken, Task> wait = wait ?? Task.Delay;

    /// <summary>The pause between two requests, so we never crowd out others.</summary>
    public Task RestAsync(CancellationToken cancel) => wait(Rest, cancel);

    /// <summary>These items as they go in a question: "wd:Q198 wd:Q64".</summary>
    public static string Values(IEnumerable<string> numbers) => string.Join(' ', numbers.Select(number => "wd:" + number));

    public static bool IsNumber(string text) => text.Length > 1 && text[0] == 'Q' && text.Skip(1).All(char.IsAsciiDigit);

    /// <summary>The answer rows, as name and value; null when Wikidata did not answer. A busy or unreachable Wikidata is asked again.</summary>
    public Task<List<Dictionary<string, string>>?> AskAsync(string query, CancellationToken cancel) =>
        AskAsync(Endpoint, "format=json&query=" + Uri.EscapeDataString(Prefixes + query), Tries, cancel);

    /// <summary>Asks the fast server; null when it did not answer, even after waiting out its limit.</summary>
    public Task<List<Dictionary<string, string>>?> AskFastAsync(string query, CancellationToken cancel) =>
        AskAsync(FastEndpoint, "timeout=30s&query=" + Uri.EscapeDataString(Prefixes + query), FastTries, cancel);

    private async Task<List<Dictionary<string, string>>?> AskAsync(string endpoint, string body, int tries, CancellationToken cancel)
    {
        for (var attempt = 1; attempt <= tries; attempt++)
        {
            var pause = FirstPause * attempt;
            string reason;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/x-www-form-urlencoded"),
                };
                request.Headers.Accept.ParseAdd("application/sparql-results+json");
                using var response = await http.SendAsync(request, cancel);
                if (response.IsSuccessStatusCode)
                {
                    return Read(await response.Content.ReadAsStringAsync(cancel));
                }

                if (response.StatusCode != HttpStatusCode.TooManyRequests && response.StatusCode < HttpStatusCode.InternalServerError)
                {
                    report?.Invoke($"{ServerOf(endpoint)} refused the question ({(int)response.StatusCode})");
                    return null;                            // our question was refused: asking again does not help
                }

                pause = response.Headers.RetryAfter?.Delta ?? pause;
                reason = $"answered {(int)response.StatusCode}";
            }
            catch (Exception problem) when (problem is HttpRequestException || (problem is TaskCanceledException && !cancel.IsCancellationRequested))
            {
                reason = $"did not answer ({problem.Message})";
            }
            catch (JsonException problem)
            {
                report?.Invoke($"{ServerOf(endpoint)} gave an unreadable answer ({problem.Message})");
                return null;
            }

            if (attempt < tries)
            {
                report?.Invoke($"{ServerOf(endpoint)} {reason}; asking again in {pause.TotalSeconds:N0} s");
                await wait(pause, cancel);
            }
            else
            {
                report?.Invoke($"{ServerOf(endpoint)} {reason}; giving up after {tries} tries");
            }
        }

        return null;
    }

    private static string ServerOf(string endpoint) => new Uri(endpoint).Host;

    private static List<Dictionary<string, string>> Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var rows = new List<Dictionary<string, string>>();
        foreach (var binding in document.RootElement.GetProperty("results").GetProperty("bindings").EnumerateArray())
        {
            var row = new Dictionary<string, string>();
            foreach (var field in binding.EnumerateObject())
            {
                if (field.Value.TryGetProperty("value", out var value) && value.GetString() is { } text)
                {
                    row[field.Name] = text;
                }
            }

            rows.Add(row);
        }

        return rows;
    }

    /// <summary>The year of a Wikidata date like "1944-09-17T00:00:00Z" ("-0490-..." is 490 BC), or null when it has none.</summary>
    public static int? YearOf(string? when)
    {
        if (string.IsNullOrEmpty(when))
        {
            return null;
        }

        var digits = when.TrimStart('+', '-').Split('-')[0];
        return int.TryParse(digits, out var year) ? (when[0] == '-' ? -year : year) : null;
    }

    /// <summary>"http://www.wikidata.org/entity/Q198" gives "Q198"; anything that is not a Wikidata item gives "".</summary>
    public static string NumberOf(string? uri)
    {
        var number = uri is null ? "" : uri[(uri.LastIndexOf('/') + 1)..];
        return IsNumber(number) ? number : "";
    }
}
