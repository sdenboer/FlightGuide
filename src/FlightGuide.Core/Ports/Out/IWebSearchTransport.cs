namespace FlightGuide.Core.Ports.Out;

/// <summary>The line to the web search (Serper): the question goes out, Google's answer as JSON text comes back.</summary>
public interface IWebSearchTransport
{
    string Search(string apiKey, string query);
}
