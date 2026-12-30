using System.ComponentModel;
using System.Globalization;
using FlightGuide.ClaudeTools.App;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Services.Conversation;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace FlightGuide.ClaudeTools.Mcp;

/// <summary>
/// The guide's tools for Claude Desktop: flightguide (the guide's instructions), guide_book, look and find. Each one only asks the running FlightGuide app and hands its
/// answer back unchanged. The descriptions (<see cref="ToolTexts"/>) are tried out in flight, because they decide
/// when Claude uses each tool.
/// </summary>
[McpServerToolType]
internal sealed class GuideTools(IAppConnection app)
{
    public const string NotRunning = "FlightGuide is not running. Start FlightGuide first.";

    [McpServerTool(Name = "flightguide"), Description(ToolTexts.Instructions)]
    public CallToolResult Instructions() => Answer(ToolRoutes.Instructions);

    [McpServerTool(Name = "guide_book"), Description(ToolTexts.GuideBook)]
    public CallToolResult GuideBook() => Answer(ToolRoutes.GuideBook);

    [McpServerTool(Name = "look"), Description(ToolTexts.Look)]
    public CallToolResult Look(
        [Description(ToolTexts.LookClock)] int? clock = null,
        [Description(ToolTexts.LookDistance)] double? distance_nm = null)
    {
        var asked = new List<string>();
        if (clock is not null)
        {
            asked.Add($"clock={clock.Value.ToString(CultureInfo.InvariantCulture)}");
        }

        if (distance_nm is not null)
        {
            asked.Add($"distance_nm={distance_nm.Value.ToString(CultureInfo.InvariantCulture)}");
        }

        return Answer(asked.Count == 0 ? ToolRoutes.Look : $"{ToolRoutes.Look}?{string.Join('&', asked)}");
    }

    [McpServerTool(Name = "find"), Description(ToolTexts.Find)]
    public CallToolResult Find([Description(ToolTexts.FindName)] string name)
    {
        return Answer($"{ToolRoutes.Find}?name={Uri.EscapeDataString(name)}");
    }

    /// <summary>The app's answer as it is; when something went wrong, the guide is told in words what it was.</summary>
    private CallToolResult Answer(string pathAndQuery)
    {
        try
        {
            return Text(app.Get(pathAndQuery), isError: false);
        }
        catch (AppNotRunningException)
        {
            return Text(NotRunning, isError: false);
        }
        catch (AppFailedException problem)
        {
            return Text(problem.Message, isError: true);
        }
    }

    private static CallToolResult Text(string text, bool isError) => new()
    {
        Content = [new TextContentBlock { Text = text }],
        IsError = isError,
    };
}
