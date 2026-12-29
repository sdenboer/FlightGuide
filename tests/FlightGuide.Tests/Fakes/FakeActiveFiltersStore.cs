using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

internal sealed class FakeActiveFiltersStore : IActiveFiltersStore
{
    public SavedFilterChoices Saved { get; private set; } = SavedFilterChoices.Nothing;

    public void Save(SavedFilterChoices saved) => Saved = saved;
}
