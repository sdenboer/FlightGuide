using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Settings;

namespace FlightGuide.Tests.Fakes;

/// <summary>A model list that a test fills. Empty: never downloaded.</summary>
internal sealed class FakeModelCatalog : IModelCatalog
{
    public Dictionary<GuideAi, IReadOnlyList<CatalogModel>> Models { get; } = [];

    public static ModelChoices NoChoices => new(new FakeModelCatalog());

    public static CatalogModel Model(string id, double? price) =>
        new(id, $"Name of {id}", WritesOnlyText: true, UsesTools: true, IsReleased: true, price);

    public IReadOnlyList<CatalogModel> ModelsOf(GuideAi ai) => Models.GetValueOrDefault(ai, []);
}
