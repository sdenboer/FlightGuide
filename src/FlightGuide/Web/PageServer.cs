using System.Text.Json;
using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Filters;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Web.Pages;

namespace FlightGuide.Web;

/// <summary>
/// The server at http://127.0.0.1:47801 (only this PC can reach it): FlightGuide's pages, the small JSON answers the toolbar panel
/// in the sim asks for, and the map tiles (through this app, so OpenStreetMap's tile policy is kept).
/// </summary>
internal sealed class PageServer(
    ITourGuide guide,
    ActivityLog log,
    AppStopper app,
    FilterPicker filters,
    SettingsEditor settings,
    DataJobs data,
    ReadyToFlyChecks checks,
    ClaudeDesktopSetup setup,
    PushToTalk pushToTalk,
    QuietKey quietKey,
    VoiceChat voiceChat,
    Subtitles subtitles,
    ToolbarAddons toolbarAddons,
    AppUpdate appUpdate,
    AppRemoval appRemoval,
    PlaceFacts facts,
    IDesktopTools tools,
    string tilesFolder,
    int port)
{
    private const string TilesStayForADay = "public, max-age=86400";

    public WebApplication Build()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        BlazorPages.AddServices(builder.Services);
        builder.Services
            .AddSingleton(guide).AddSingleton(log).AddSingleton(filters).AddSingleton(settings).AddSingleton(data)
            .AddSingleton(checks).AddSingleton(setup).AddSingleton(pushToTalk).AddSingleton(quietKey).AddSingleton(voiceChat)
            .AddSingleton(toolbarAddons).AddSingleton(appUpdate).AddSingleton(appRemoval);
        var page = builder.Build();
        page.Use(OwnPageOnly.RefuseOthers(log));
        page.Use(LogFailures);
        MapFiles(page);
        MapPanel(page);
        SubtitleEndpoint.Map(page, subtitles);
        MapTests(page);
        ToolEndpoints.Map(page, tools, setup, log);
        BlazorPages.Map(page);
        return page;
    }

    /// <summary>The files of the pages and the panel, and the map tiles.</summary>
    private void MapFiles(WebApplication page)
    {
        page.MapGet("/{**file}", (string file) => PageFiles.Read(file));
        page.MapGet("/panel/font.ttf", () => PageFiles.WindowsFont("segoeui.ttf"));
        page.MapGet("/panel/font-semibold.ttf", () => PageFiles.WindowsFont("seguisb.ttf"));
        page.MapGet("/favicon.ico", () => Results.StatusCode(StatusCodes.Status204NoContent));

        var tiles = new TileProxy(tilesFolder, () => settings.Current.TileUrl, log: log);
        page.MapGet("/tiles/{z:int}/{x:int}/{y:int}.png", (HttpContext context, int z, int x, int y, CancellationToken cancel) =>
        {
            // The page keeps a tile for a day, so panning back and forth does not ask this app again.
            context.Response.OnStarting(() =>
            {
                if (context.Response.StatusCode == StatusCodes.Status200OK)
                {
                    context.Response.Headers.CacheControl = TilesStayForADay;
                }

                return Task.CompletedTask;
            });
            return tiles.TileAsync(z, x, y, cancel);
        });
    }

    /// <summary>What goes wrong in an answer to the page. Only the path: the rest of an address can have a place in it.</summary>
    private async Task LogFailures(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception problem) when (problem is not OperationCanceledException)
        {
            log.Failure($"Page {context.Request.Path}", problem);
            throw;
        }
    }

    /// <summary>What the toolbar panel in the sim reads and sends.</summary>
    private void MapPanel(WebApplication page)
    {
        page.MapGet("/api/status", () => Json(Status()));
        page.MapGet("/api/article", (string link, bool full) => Article(link, full));
        page.MapGet("/api/picture", (string link) => ArticleTitle.FromLink(link) is { } article ? Json(facts.PictureOf(article)) : Results.NotFound());
        page.MapGet("/api/filters", () => Json(filters.Listing()));
        page.MapPost("/api/tour", Posted(body => filters.PickTour(body.Text("tour") ?? "")));
        page.MapPost("/api/fame", Posted(body => filters.SetFame(body.Text("fame") ?? "")));
        page.MapPost("/api/pick", Posted(body => new { Picks = settings.SetPicked(PickOf(body), body.Switch("pick") ?? false) }));
        page.MapPost("/api/flight-plan", Posted(body => { guide.SetFlightPlan(PointsOf(body)); return new { Done = true }; }));
        page.MapPost("/api/tell-about", Posted(body => new { Started = voiceChat.TellAbout(MarkerOf(body)) }));
        page.MapPost("/api/read-aloud", Posted(body => new { Started = ReadAloud(body) }));
        page.MapPost("/api/stop-reading", Posted(_ => { voiceChat.StopReading(); return new { Done = true }; }));
        page.MapPost("/api/talk", Posted(body => { pushToTalk.HoldOnThePanel(body.Switch("hold") ?? false); return new { Done = true }; }));
        page.MapPost("/api/page-error", Posted(body => { log.Failure("The page", body.Text("problem") ?? ""); return new { Logged = true }; }));
    }

    /// <summary>For tests and test flights: what the guide knows now, and a way to stop an app without a window.</summary>
    private void MapTests(WebApplication page)
    {
        page.MapGet("/api/notes", () => Json(PageJson.Of(guide.CurrentNotes())));
        page.MapPost("/api/quit", Posted(_ => { app.Stop(); return new { Stopping = true }; }));
    }

    /// <summary>The text of a Wikipedia article, for the toolbar panel: the sim's old browser cannot be trusted with Wikipedia's own page.</summary>
    private IResult Article(string link, bool isFull)
    {
        if (ArticleTitle.FromLink(link) is not { } article)
        {
            return Results.NotFound();
        }

        return facts.ToRead(article, isFull) is { } sections ? Json(sections) : Results.StatusCode(StatusCodes.Status502BadGateway);
    }

    /// <summary>The page sends the text it shows: what you hear is always what you see, also without internet.</summary>
    private bool ReadAloud(JsonElement body) => voiceChat.ReadAloud(
        new SectionBeingRead(body.Text("link") ?? "", body.Text("section") ?? ""), body.Text("title") ?? "", body.Text("text") ?? "");

    private static IResult Json(object? answer) => Results.Text(JsonSerializer.Serialize(answer, PageJson.Options), "application/json");

    /// <summary>A POST route: reads the JSON the page sent, answers with JSON, and says what went wrong in words.</summary>
    private Delegate Posted(Func<JsonElement, object> answer)
    {
        return async (HttpRequest request) =>
        {
            try
            {
                using var reader = new StreamReader(request.Body);
                var sent = await reader.ReadToEndAsync();
                using var body = JsonDocument.Parse(sent.Length == 0 ? "{}" : sent);      // a button without a body sends nothing
                return Json(answer(body.RootElement));
            }
            catch (Exception problem) when (problem is not OperationCanceledException)
            {
                log.Failure($"Page {request.Path}", problem);
                return Results.Text(JsonSerializer.Serialize(new { Error = problem.Message }, PageJson.Options), "application/json", statusCode: 500);
            }
        };
    }

    /// <summary>The marker of a place, as the page got it.</summary>
    private static MapMarker MarkerOf(JsonElement body) => new(
        body.Text("name") ?? "", body.Text("type") ?? "", body.Text("list") ?? "", body.Text("filter"), body.Switch("wikipedia") ?? false,
        body.Number("lat") ?? 0, body.Number("lon") ?? 0, body.Text("id"), body.Text("description"), Wikidata: body.Text("wikidata"));

    /// <summary>The points of the flight plan, in order.</summary>
    private static IReadOnlyList<LatLon> PointsOf(JsonElement body) =>
        [.. body.GetProperty("points").EnumerateArray().Select(point => new LatLon(point.GetProperty("lat").GetDouble(), point.GetProperty("lon").GetDouble()))];

    /// <summary>The place the panel picked (or took off): its id, and what it is and where, as the map showed it.</summary>
    private static PickedPlace PickOf(JsonElement body)
    {
        if (body.Text("id") is not { Length: > 0 } id)
        {
            throw new ArgumentException("A pick needs the place's id.");
        }

        return new PickedPlace(
            id, body.Text("name") ?? "", body.Text("type") ?? "", body.Text("filter"),
            body.Number("lat") ?? 0, body.Number("lon") ?? 0, body.Switch("wikipedia") ?? false, body.Text("about"), body.Text("wikipedia_link"));
    }

    private object Status()
    {
        var key = pushToTalk.State;
        var notes = guide.CurrentNotes();
        var map = guide.CurrentMap();
        return new
        {
            flight = PageJson.Of(notes),
            map,
            fame = filters.Fame,
            groups = PlaceGroups.Of(notes, map, ListWording.ToolbarPanel),
            ptt = key,
            pttEnabled = key.Key.Length > 0,
            usesAi = settings.Current.UseAi,
            voiceChat = voiceChat.State(),
        };
    }
}
