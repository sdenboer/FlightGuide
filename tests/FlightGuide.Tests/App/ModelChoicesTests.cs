using System.Net;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Settings;
using FlightGuide.ModelsDev;
using FlightGuide.Tests.Fakes;
using static FlightGuide.Tests.Fakes.FakeModelCatalog;

namespace FlightGuide.Tests.App;

/// <summary>The model dropdown and the max price: which models you can choose, and where the list comes from.</summary>
public sealed class ModelChoicesTests : IDisposable
{
    private const string Downloaded = """
        {
          "anthropic": { "models": {
            "claude-haiku-5-5": { "name": "Claude Haiku 5.5", "tool_call": true, "modalities": { "input": ["text"], "output": ["text"] }, "cost": { "input": 0.1, "output": 0.5 } } } },
          "openai": { "models": {
            "gpt-6-luna": { "name": "GPT-6 Luna", "tool_call": true, "modalities": { "output": ["text"] }, "cost": { "output": 0.5 } },
            "gpt-draws": { "name": "GPT Draws", "tool_call": false, "modalities": { "output": ["text", "image"] }, "status": "beta" } } },
          "google": { "models": {
            "gemini-3.5-flash-lite": { "name": "Gemini 3.5 Flash Lite", "tool_call": true, "modalities": { "output": ["text"] }, "cost": { "output": 2.5 } } } },
          "somebody-else": { "models": {} }
        }
        """;

    private readonly FakeSettings store = new();
    private readonly FakeModelCatalog catalog = new();
    private readonly SettingsEditor page;
    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-models-").FullName;
    private readonly List<string> log = [];

    public ModelChoicesTests() => page = new SettingsEditor(store, new FakeSecretStore(), new ModelChoices(catalog));

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private string SavedList => Path.Combine(folder, "ai_models.json");

    // ----- the dropdown
    [Fact]
    public void The_cheapest_model_is_first_and_each_one_has_its_price_sign()
    {
        catalog.Models[GuideAi.OpenAi] = [Model("d", 10.5), Model("c", 10), Model("b", 5), Model("gpt-6-luna", 2.5)];
        store.Current = store.Current with { MaxModelPrice = 100 };

        Assert.Equal(["Name of gpt-6-luna\u2003$", "Name of b\u2003$$", "Name of c\u2003$$$", "Name of d\u2003$$$$"], OpenAiOptions().Select(option => option.Text));
    }

    [Fact]
    public void Only_models_that_can_be_the_guide_are_offered()
    {
        catalog.Models[GuideAi.OpenAi] =
        [
            Model("gpt-6-luna", 0.5),
            Model("too expensive", 10.01),
            Model("without a price", null),
            Model("draws", 1) with { WritesOnlyText = false },
            Model("no tools", 1) with { UsesTools = false },
            Model("old", 1) with { IsReleased = false },
            Model("doctor", 1) with { Name = "GPT-6 Luna Healthcare" },
        ];

        Assert.Equal(["gpt-6-luna"], OpenAiOptions().Select(option => option.Id));
    }

    [Fact]
    public void The_chosen_model_is_always_there()
    {
        store.Current = store.Current with { OpenAiModel = "gone" };
        Assert.Equal([new ModelOption("gone", "gone")], OpenAiOptions());

        catalog.Models[GuideAi.OpenAi] = [Model("gpt-6-luna", 0.5), Model("gone", 40)];
        Assert.Equal(["gpt-6-luna", "gone"], OpenAiOptions().Select(option => option.Id));
    }

    // ----- the max price
    [Fact]
    public void Lowering_the_max_price_goes_back_to_the_default_model_of_every_ai_that_is_above_it_and_says_so()
    {
        catalog.Models[GuideAi.OpenAi] = [Model("gpt-6-luna", 0.5), Model("astra", 30)];
        catalog.Models[GuideAi.Claude] = [Model("sonnet", 10)];
        store.Current = store.Current with { MaxModelPrice = 40, OpenAiModel = "astra", ClaudeModel = "sonnet", GeminiModel = "not in the list" };

        var notes = page.Save(now => now with { MaxModelPrice = 10 });

        Assert.Equal(["Name of astra is above your limit, so Name of gpt-6-luna is chosen."], notes);
        Assert.Equal(("gpt-6-luna", "sonnet", "not in the list"), (store.Current.OpenAiModel, store.Current.ClaudeModel, store.Current.GeminiModel));
    }

    [Fact]
    public void A_model_that_became_more_expensive_stays_chosen()
    {
        catalog.Models[GuideAi.OpenAi] = [Model("sol", 12)];
        store.Current = store.Current with { OpenAiModel = "sol" };

        Assert.Empty(page.Save(now => now with { MaxModelPrice = 10 }));
        Assert.Empty(page.Save(now => now with { MaxModelPrice = 11 }));

        Assert.Equal("sol", store.Current.OpenAiModel);
    }

    [Fact]
    public void The_max_price_is_never_below_what_the_default_models_cost()
    {
        page.Save(now => now with { MaxModelPrice = 0 });

        Assert.Equal(2.5, store.Current.MaxModelPrice);
    }

    // ----- the list of models.dev
    [Fact]
    public void The_downloaded_list_is_read_and_kept()
    {
        var list = Load(() => Ok(Downloaded));

        Assert.Equal(
            [new CatalogModel("gpt-6-luna", "GPT-6 Luna", true, true, true, 0.5), new CatalogModel("gpt-draws", "GPT Draws", false, false, false, null)],
            list.ModelsOf(GuideAi.OpenAi));
        Assert.Equal("claude-haiku-5-5", Assert.Single(list.ModelsOf(GuideAi.Claude)).Id);
        Assert.Equal(2.5, Assert.Single(list.ModelsOf(GuideAi.Gemini)).OutputPrice);
        Assert.True(File.Exists(SavedList));
        Assert.Empty(log);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("<html>Be right back</html>")]
    [InlineData("""{ "anthropic": { "models": {} }, "openai": { "models": {} }, "google": { "models": {} } }""")]
    public void After_a_bad_download_the_list_of_last_time_is_used(string download)
    {
        Load(() => Ok(Downloaded));
        var saved = File.ReadAllText(SavedList);

        var list = Load(() => Ok(download));

        Assert.Equal(2, list.ModelsOf(GuideAi.OpenAi).Count);
        Assert.Equal(saved, File.ReadAllText(SavedList));
        Assert.StartsWith("Could not download the model list", Assert.Single(log));
    }

    [Fact]
    public void Without_internet_the_first_time_there_is_no_list()
    {
        var list = Load(() => throw new HttpRequestException("No such host is known."));

        Assert.Empty(list.ModelsOf(GuideAi.OpenAi));
        Assert.Equal(["Could not download the model list: No such host is known."], log);
    }

    private IReadOnlyList<ModelOption> OpenAiOptions() => page.Read().Models[GuideAi.OpenAi];

    private ModelsDevCatalog Load(Func<HttpResponseMessage> answer)
    {
        var list = new ModelsDevCatalog(new HttpClient(new FakeHttpHandler((_, _) => answer())), SavedList, log.Add);
        list.Load();
        return list;
    }

    private static HttpResponseMessage Ok(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text) };
}
