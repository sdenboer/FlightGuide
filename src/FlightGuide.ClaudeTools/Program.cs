using FlightGuide.ClaudeTools.App;
using FlightGuide.ClaudeTools.Mcp;
using FlightGuide.Core.Ports;

namespace FlightGuide.ClaudeTools;

/// <summary>
/// Claude Desktop's tools (guide_book, look, find) as a program of their own: MCP over stdin/stdout in, the running FlightGuide's local
/// address out. It owns no data and writes no files. This is the only place where the parts are put together.
/// </summary>
internal static class Program
{
    private static void Main()
    {
        var app = new AppOverHttp(ToolRoutes.PagePort);
        app.SayHello();
        ClaudeToolsServer.RunAsync(app).GetAwaiter().GetResult();
    }
}
