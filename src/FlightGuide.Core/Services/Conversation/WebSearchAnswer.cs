using System.Text.Json.Nodes;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>Google's answer kept short for the guide: the answer box, the knowledge panel and three snippets.</summary>
public static class WebSearchAnswer
{
    private const int ResultsKept = 3;

    public static JsonObject Shorten(string searchJson)
    {
        var data = JsonNode.Parse(searchJson)!.AsObject();
        var shortened = new JsonObject();
        if (data["answerBox"] is JsonObject answerBox)
        {
            shortened["answer"] = Only(answerBox, "title", "answer", "snippet");
        }

        if (data["knowledgeGraph"] is JsonObject graph)
        {
            shortened["about"] = Only(graph, "title", "type", "description", "attributes");
        }

        var results = (data["organic"] as JsonArray ?? []).Take(ResultsKept)
            .Select(result => (JsonNode)new JsonObject { ["title"] = result?["title"]?.DeepClone(), ["snippet"] = result?["snippet"]?.DeepClone() });
        shortened["results"] = new JsonArray(results.ToArray());
        return shortened;
    }

    private static JsonObject Only(JsonObject from, params string[] names)
    {
        var kept = new JsonObject();
        foreach (var name in names.Where(name => from.ContainsKey(name)))
        {
            kept[name] = from[name]!.DeepClone();
        }

        return kept;
    }
}
