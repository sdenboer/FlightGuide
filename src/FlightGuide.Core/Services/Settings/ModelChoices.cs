using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Core.Services.Settings;

/// <summary>The models you can choose from on the page: those that can be the guide, up to your max price.</summary>
public sealed class ModelChoices(IModelCatalog catalog)
{
    /// <summary>The healthcare models are for hospitals: they cost the same and are no better at a tour.</summary>
    private const string Healthcare = "healthcare";

    /// <summary>An em space: the page would show two normal ones as one.</summary>
    private const string Gap = "\u2003";

    private const double CheapUpTo = 2.5;
    private const double ModerateUpTo = 5;
    private const double PriceyUpTo = 10;

    /// <summary>The cheapest first. The chosen model is always one of them, whatever the catalog says.</summary>
    public IReadOnlyList<ModelOption> For(GuideAi ai, GuideSettings settings)
    {
        var chosen = settings.ModelOf(ai);
        var options = catalog.ModelsOf(ai)
            .Where(model => model.Id == chosen || CanBeTheGuide(model, settings.MaxModelPrice))
            .OrderBy(model => model.OutputPrice ?? 0)
            .ThenBy(model => model.Name, StringComparer.Ordinal)
            .Select(model => new ModelOption(model.Id, model.Name + (model.OutputPrice is { } price ? Gap + PriceSign(price) : "")))
            .ToList();
        if (options.All(option => option.Id != chosen))
        {
            options.Insert(0, new ModelOption(chosen, chosen));
        }

        return options;
    }

    /// <summary>
    /// For when you lower the max price: every AI whose chosen model costs more goes back to its default model. What was changed goes to
    /// <paramref name="notes"/>, in words.
    /// </summary>
    public GuideSettings WithinMaxPrice(GuideSettings settings, List<string> notes)
    {
        foreach (var ai in GuideAi.All)
        {
            var chosen = settings.ModelOf(ai);
            if (chosen != ai.DefaultModel && Find(ai, chosen)?.OutputPrice > settings.MaxModelPrice)
            {
                notes.Add($"{NameOf(ai, chosen)} is above your limit, so {NameOf(ai, ai.DefaultModel)} is chosen.");
                settings = settings.WithModel(ai, ai.DefaultModel);
            }
        }

        return settings;
    }

    private static bool CanBeTheGuide(CatalogModel model, double maxPrice) =>
        model is { WritesOnlyText: true, UsesTools: true, IsReleased: true }
        && model.OutputPrice <= maxPrice
        && !model.Name.Contains(Healthcare, StringComparison.OrdinalIgnoreCase);

    /// <summary>Always the same sign for the same price, whatever your max price is.</summary>
    private static string PriceSign(double price) => price switch
    {
        <= CheapUpTo => "$",
        <= ModerateUpTo => "$$",
        <= PriceyUpTo => "$$$",
        _ => "$$$$",
    };

    private CatalogModel? Find(GuideAi ai, string id) => catalog.ModelsOf(ai).FirstOrDefault(model => model.Id == id);

    private string NameOf(GuideAi ai, string id) => Find(ai, id)?.Name ?? id;
}

public sealed record ModelOption(string Id, string Text);
