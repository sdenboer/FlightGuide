using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.ModelsDev;

/// <summary>
/// The model list of models.dev, a public catalog of AI models. It is downloaded at every start; the last good one is kept in a file,
/// so without internet (or with a broken download) the list is the one from last time.
/// </summary>
internal sealed class ModelsDevCatalog(HttpClient client, string savedFile, Action<string> log) : IModelCatalog
{
    private const string Url = "https://models.dev/api.json";
    private const string Text = "text";

    private static readonly string[] NotReleased = ["alpha", "beta", "deprecated"];

    /// <summary>What models.dev calls the companies.</summary>
    private static readonly Dictionary<GuideAi, string> CompanyOf = new()
    {
        [GuideAi.Claude] = "anthropic",
        [GuideAi.OpenAi] = "openai",
        [GuideAi.Gemini] = "google",
    };

    private volatile Dictionary<GuideAi, IReadOnlyList<CatalogModel>> models = [];

    public IReadOnlyList<CatalogModel> ModelsOf(GuideAi ai) => models.GetValueOrDefault(ai, []);

    /// <summary>First the saved list, then the one of today.</summary>
    public void Load()
    {
        Try("read the saved model list", () =>
        {
            if (File.Exists(savedFile))
            {
                models = Read(File.ReadAllText(savedFile));
            }
        });
        Try("download the model list", () =>
        {
            var downloaded = Download();
            models = Read(downloaded);                             // throws when something is missing, so a bad list is never saved
            File.WriteAllText(savedFile + ".new", downloaded);
            File.Move(savedFile + ".new", savedFile, overwrite: true);
        });
    }

    private void Try(string what, Action work)
    {
        try
        {
            work();
        }
        catch (Exception problem)
        {
            log($"Could not {what}: {problem.Message}");
        }
    }

    /// <summary>Only the companies FlightGuide knows: the whole list is more than 7 MB.</summary>
    private string Download()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Url);
        using var response = client.Send(request);
        response.EnsureSuccessStatusCode();
        var all = JsonNode.Parse(response.Content.ReadAsStream())!;
        var ours = CompanyOf.Values.Select(company => KeyValuePair.Create(company, all[company]?.DeepClone()));
        return new JsonObject(ours).ToJsonString();
    }

    private static Dictionary<GuideAi, IReadOnlyList<CatalogModel>> Read(string json)
    {
        var companies = JsonNode.Parse(json)!;
        return CompanyOf.ToDictionary(entry => entry.Key, entry => ReadModels(entry.Value, companies[entry.Value]?["models"] as JsonObject));
    }

    private static IReadOnlyList<CatalogModel> ReadModels(string company, JsonObject? models)
    {
        if (models is null || models.Count == 0)
        {
            throw new InvalidDataException($"it has no models of {company}");
        }

        return models.Select(model => ReadModel(model.Key, model.Value!)).ToList();
    }

    private static CatalogModel ReadModel(string id, JsonNode model) => new(
        id,
        (string?)model["name"] ?? id,
        WritesOnlyText: model["modalities"]?["output"] is JsonArray { Count: 1 } output && (string?)output[0] == Text,
        UsesTools: (bool?)model["tool_call"] ?? false,
        IsReleased: !NotReleased.Contains((string?)model["status"]),
        (double?)model["cost"]?["output"]);
}
