using System.Text.Json.Nodes;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Core.Services.Settings;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>The tools the AI may call in API mode: look and find (the guide book comes with every message), what's next, a recap and a planned tour, and web search when there is a Serper key.</summary>
public sealed class ApiTools(
    ILookAndFind places, IWebSearchTransport search, ISecretStore secrets, ITourGuide guide, SettingsEditor settings,
    ActivityLog? log = null)
{
    private const string LookName = "look";
    private const string FindName = "find";
    private const string WhatsNextName = "whats_next";
    private const string FlightRecapName = "flight_recap";
    private const string PlanTourName = "plan_tour";
    private const string AcceptPlanName = "accept_plan";
    private const string WebSearchName = "web_search";

    private TourPlan plan = TourPlan.Empty;                        // the latest one, until the pilot says yes

    /// <summary>Only with a Serper key.</summary>
    public bool CanSearchWeb => SerperKey().Length > 0;

    public IReadOnlyList<ChatTool> Definitions()
    {
        var tools = new List<ChatTool>
        {
            new(LookName, ToolTexts.Look, LookSchema()),
            new(FindName, ToolTexts.Find, FindSchema()),
            new(WhatsNextName, ToolTexts.WhatsNext, NoArguments()),
            new(FlightRecapName, ToolTexts.FlightRecap, NoArguments()),
            new(PlanTourName, ToolTexts.PlanTour, NoArguments()),
            new(AcceptPlanName, ToolTexts.AcceptPlan, NoArguments()),
        };
        if (CanSearchWeb)
        {
            tools.Add(new ChatTool(WebSearchName, ToolTexts.WebSearch, WebSearchSchema()));
        }

        return tools;
    }

    /// <summary>The answer as JSON text. When something goes wrong, the AI is told in words what it was.</summary>
    public string Run(string name, JsonObject arguments, GuideBook guideBook)
    {
        try
        {
            JsonNode? answer = name switch
            {
                LookName => PageJson.Of(places.Look(guideBook, (int?)arguments["clock"], (double?)arguments["distance_nm"])),
                FindName => PageJson.Of(places.Find(guideBook, (string)arguments["name"]!)),
                WhatsNextName => guide.WhatsNext() is { } next ? PageJson.Of([next]) : JsonValue.Create("Nothing special ahead that you haven't told about yet."),
                FlightRecapName => guide.ToldSoFar() is { Count: > 0 } told ? PageJson.Of(told) : JsonValue.Create("Nothing yet: you haven't told about any place this flight."),
                PlanTourName => PlanTour(),
                AcceptPlanName => AcceptPlan(),
                WebSearchName => WebSearch((string)arguments["query"]!),
                _ => throw new InvalidOperationException($"There is no tool called {name}."),
            };
            return answer?.ToJsonString(PageJson.Options) ?? "null";
        }
        catch (Exception problem)
        {
            log?.Failure($"tool {name}", problem);
            return $"{problem.GetType().Name}: {problem.Message}";
        }
    }

    private JsonNode? PlanTour()
    {
        plan = guide.PlanTour();
        return plan.Stops.Count > 0 ? PageJson.Of(plan.Stops) : JsonValue.Create("Nothing to plan: there are no recommendations around here that you haven't told about yet.");
    }

    /// <summary>The stops become picks, after the ones that are there already.</summary>
    private JsonValue AcceptPlan()
    {
        if (plan.Picks.Count == 0)
        {
            return JsonValue.Create("There is no plan to accept. Use plan_tour first.");
        }

        foreach (var stop in plan.Picks)
        {
            settings.SetPicked(stop, pick: true);
        }

        var names = string.Join(", ", plan.Picks.Select(stop => stop.Name));
        plan = TourPlan.Empty;
        return JsonValue.Create($"Done, these are on the map as my picks: {names}.");
    }

    private JsonObject WebSearch(string query) => WebSearchAnswer.Shorten(search.Search(SerperKey(), query));

    private string SerperKey() => secrets.Load(SettingsEditor.SerperKeyName);

    private static JsonObject NoArguments() => new() { ["type"] = "object", ["properties"] = new JsonObject() };

    private static JsonObject LookSchema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["clock"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = 12, ["description"] = ToolTexts.LookClock },
            ["distance_nm"] = new JsonObject { ["type"] = "number", ["minimum"] = 0, ["description"] = ToolTexts.LookDistance },
        },
    };

    private static JsonObject FindSchema() => new()
    {
        ["type"] = "object",
        ["required"] = new JsonArray("name"),
        ["properties"] = new JsonObject { ["name"] = new JsonObject { ["type"] = "string", ["description"] = ToolTexts.FindName } },
    };

    private static JsonObject WebSearchSchema() => new()
    {
        ["type"] = "object",
        ["required"] = new JsonArray("query"),
        ["properties"] = new JsonObject { ["query"] = new JsonObject { ["type"] = "string" } },
    };
}
