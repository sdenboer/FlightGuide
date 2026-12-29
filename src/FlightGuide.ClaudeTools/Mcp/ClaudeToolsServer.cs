using FlightGuide.ClaudeTools.App;
using FlightGuide.Core.Services.Conversation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FlightGuide.ClaudeTools.Mcp;

/// <summary>
/// The tools server that Claude Desktop starts. It talks MCP over stdin and stdout, so nothing else may be written to stdout:
/// problems go to stderr, which ends up in Claude Desktop's logs.
/// </summary>
internal static class ClaudeToolsServer
{
    public static async Task RunAsync(IAppConnection app)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(console => console.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Services.AddSingleton(app);
        builder.Services
            .AddMcpServer(server =>
            {
                server.ServerInfo = new() { Name = "FlightGuide", Version = typeof(ClaudeToolsServer).Assembly.GetName().Version!.ToString(fieldCount: 3) };
                server.ServerInstructions = ToolTexts.DesktopLine;      // for when Claude Desktop reads it
            })
            .WithStdioServerTransport()
            .WithTools<GuideTools>();
        await builder.Build().RunAsync();
    }
}
