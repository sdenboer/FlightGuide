using System.Text.Json;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Web;

/// <summary>What the subtitles window in the sim asks for a few times a second, so it is only the text.</summary>
internal static class SubtitleEndpoint
{
    public static void Map(WebApplication page, Subtitles subtitles) => page.MapGet("/api/subtitle", () =>
        Results.Text(JsonSerializer.Serialize(new { Text = subtitles.Text() }, PageJson.Options), "application/json"));
}
