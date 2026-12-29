using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.Filters;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>Settings and filter choices that a test can change.</summary>
internal sealed class FakeSettings : ISettingsStore, ISelectedFilters
{
    public GuideSettings Current { get; set; } = new();

    public IReadOnlyList<string> Problems { get; set; } = [];

    public void Save(GuideSettings settings) => Current = settings;

    /// <summary>Every place counts, and the peaks are on, unless a test sets another Fame step.</summary>
    ActiveFilters ISelectedFilters.Current => Filters;

    public ActiveFilters Filters { get; set; } = new(
        new Dictionary<string, bool> { ["peaks"] = true }, "", new FameThreshold(0, 0, MapWithoutArticle: true));
}
