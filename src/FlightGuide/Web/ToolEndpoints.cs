using System.Text.Json;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Web;

/// <summary>
/// What Claude Desktop's tools program (FlightGuide.ClaudeTools.exe) asks: guide_book, look and find. The program only forwards;
/// the answers come from here, from the data this app owns. A failure is a 500 with the reason in words.
/// </summary>
internal static class ToolEndpoints
{
    public static void Map(WebApplication page, IDesktopTools tools, ClaudeDesktopSetup setup, ActivityLog log)
    {
        page.MapGet(ToolRoutes.Instructions, () => Results.Text(setup.FullInstructions(), "text/plain; charset=utf-8"));
        page.MapGet(ToolRoutes.GuideBook, () => Answer(log, () => PageJson.Of(tools.GuideBook())));
        page.MapGet(ToolRoutes.Look, (int? clock, double? distance_nm) => Answer(log, () => PageJson.Of(tools.Look(clock, distance_nm))));
        page.MapGet(ToolRoutes.Find, (string name) => Answer(log, () => PageJson.Of(tools.Find(name))));
        page.MapPost(ToolRoutes.Hello, () =>
        {
            tools.ToolsStarted();
            return Results.Ok();
        });
    }

    private static IResult Answer(ActivityLog log, Func<System.Text.Json.Nodes.JsonNode?> ask)
    {
        try
        {
            return Results.Text(JsonSerializer.Serialize(ask(), PageJson.Options), "application/json");
        }
        catch (Exception problem)
        {
            log.Failure("A tool for Claude Desktop", problem);
            return Results.Text($"{problem.GetType().Name}: {problem.Message}", "text/plain; charset=utf-8", statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
