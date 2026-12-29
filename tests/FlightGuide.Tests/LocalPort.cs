using System.Net;
using System.Net.Sockets;

namespace FlightGuide.Tests;

/// <summary>For tests that serve a page on this PC.</summary>
internal static class LocalPort
{
    /// <summary>A port that nothing uses.</summary>
    public static int Free()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
