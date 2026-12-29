using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide;

/// <summary>What the APIs of the AIs have in common: a question in JSON, answered with a stream of events (server-sent events).</summary>
internal static class EventStream
{
    private const string DataPrefix = "data:";

    /// <summary>After its last event some APIs send this, which is not JSON.</summary>
    private const string EndMark = "[DONE]";

    private const string GooglesWrongKey = "API_KEY_INVALID";

    /// <summary>The time limit of the client only counts until the answer begins. An AI that thinks before it talks can be silent for a while.</summary>
    private static readonly TimeSpan LongestSilence = TimeSpan.FromMinutes(2);

    /// <summary>Asks, and gives the events one by one as they arrive.</summary>
    public static IEnumerable<JsonObject> Ask(HttpClient client, string api, string url, IReadOnlyDictionary<string, string> headers, JsonObject question)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(question.ToJsonString(PageJson.Options), Encoding.UTF8, "application/json"),
        };
        using var response = Send(client, api, request, headers);
        foreach (var line in Lines(api, response.Content.ReadAsStream(), LongestSilence))
        {
            if (EventIn(line) is { } data)
            {
                yield return data;
            }
        }
    }

    /// <summary>The lines as they arrive. A connection that is lost without a word would otherwise keep the guide waiting for ever.</summary>
    internal static IEnumerable<string> Lines(string api, Stream answer, TimeSpan longestSilence)
    {
        using var reader = new StreamReader(answer);
        while (NextLine(api, reader, longestSilence) is { } line)
        {
            yield return line;
        }
    }

    /// <summary>
    /// Throws a <see cref="ChatModelException"/> with what the API says when it refuses, and a <see cref="ChatNotReachableException"/>
    /// without a connection.
    /// </summary>
    public static HttpResponseMessage Send(HttpClient client, string api, HttpRequestMessage request, IReadOnlyDictionary<string, string> headers)
    {
        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);      // the check would put a mistyped key in its error message
        }

        var response = Send(client, api, request);
        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            using var body = new StreamReader(response.Content.ReadAsStream());
            var answer = body.ReadToEnd();
            throw new ChatModelException(api, (int)response.StatusCode, WhatTheApiSays(response, answer), IsKeyRefused(response.StatusCode, answer));
        }
    }

    private static HttpResponseMessage Send(HttpClient client, string api, HttpRequestMessage request)
    {
        try
        {
            return client.Send(request, HttpCompletionOption.ResponseHeadersRead);
        }
        catch (Exception problem) when (problem is HttpRequestException or OperationCanceledException)      // no connection, or the client's time limit
        {
            throw new ChatNotReachableException(api, problem);
        }
    }

    private static string? NextLine(string api, StreamReader reader, TimeSpan longestSilence)
    {
        using var silence = new CancellationTokenSource(longestSilence);
        try
        {
            return reader.ReadLineAsync(silence.Token).AsTask().GetAwaiter().GetResult();
        }
        catch (IOException problem)
        {
            throw new ChatNotReachableException(api, problem);
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException($"The answer stopped halfway: nothing came in for {longestSilence.TotalSeconds:N0} seconds.");
        }
    }

    private static JsonObject? EventIn(string line)
    {
        if (!line.StartsWith(DataPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var data = line[DataPrefix.Length..].Trim();
        return data == EndMark ? null : JsonNode.Parse(data)!.AsObject();
    }

    /// <summary>Google answers a wrong key with the status of a wrong question, and only its reason tells which of the two it is.</summary>
    private static bool IsKeyRefused(HttpStatusCode status, string answer) =>
        status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
        || (status == HttpStatusCode.BadRequest && answer.Contains(GooglesWrongKey, StringComparison.Ordinal));

    /// <summary>E.g. "invalid x-api-key" for a wrong key. Google puts its answer in a list.</summary>
    private static string WhatTheApiSays(HttpResponseMessage response, string answer)
    {
        try
        {
            using var body = JsonDocument.Parse(answer);
            var refusal = body.RootElement.ValueKind == JsonValueKind.Array ? body.RootElement[0] : body.RootElement;
            return refusal.GetProperty("error").GetProperty("message").GetString() ?? response.ReasonPhrase ?? "";
        }
        catch (Exception problem) when (problem is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            return response.ReasonPhrase ?? "";
        }
    }
}
