using FlightGuide.Core.Ports;

namespace FlightGuide.ClaudeTools.App;

/// <summary>The app over its local address (http://127.0.0.1:47801, this PC only).</summary>
internal sealed class AppOverHttp(int port) : IAppConnection
{
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(10);

    private bool saidHello;

    private readonly HttpClient client = new() { Timeout = GiveUpAfter, BaseAddress = new Uri($"http://127.0.0.1:{port}") };

    public string Get(string pathAndQuery)
    {
        SayHello();
        return Send(new HttpRequestMessage(HttpMethod.Get, pathAndQuery));
    }

    /// <summary>Tells the app that Claude Desktop started the tools: once, as soon as the app is there (so "Ready to fly?" can tell).</summary>
    public void SayHello()
    {
        if (saidHello)
        {
            return;
        }

        try
        {
            Send(new HttpRequestMessage(HttpMethod.Post, ToolRoutes.Hello));
            saidHello = true;
        }
        catch (Exception problem) when (problem is AppNotRunningException or AppFailedException)
        {
            // The app is not there yet; the next question tries again.
        }
    }

    private string Send(HttpRequestMessage request)
    {
        try
        {
            using var reply = client.Send(request);
            var text = reply.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            return reply.IsSuccessStatusCode ? text : throw new AppFailedException(text);
        }
        catch (HttpRequestException problem)
        {
            throw new AppNotRunningException(problem);
        }
        catch (TaskCanceledException problem)
        {
            throw new AppNotRunningException(problem);
        }
    }
}
