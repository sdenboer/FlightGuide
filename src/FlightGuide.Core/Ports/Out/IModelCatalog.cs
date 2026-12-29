using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Ports.Out;

/// <summary>The public list of AI models and what they cost.</summary>
public interface IModelCatalog
{
    /// <summary>Every model of this AI, or none when the list was never downloaded.</summary>
    IReadOnlyList<CatalogModel> ModelsOf(GuideAi ai);
}

/// <param name="IsReleased">Not a test version, and not on its way out.</param>
/// <param name="OutputPrice">Dollars per million tokens of answer, or null when the list has no price.</param>
public sealed record CatalogModel(string Id, string Name, bool WritesOnlyText, bool UsesTools, bool IsReleased, double? OutputPrice);
