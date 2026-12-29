using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>For a test in which nobody searches the web.</summary>
internal sealed class NoSearch : IWebSearchTransport
{
    public string Search(string apiKey, string query) => throw new NotSupportedException();
}
