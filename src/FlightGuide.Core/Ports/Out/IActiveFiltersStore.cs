using FlightGuide.Core.Domain.Filters;

namespace FlightGuide.Core.Ports.Out;

/// <summary>Where your tour, Fame step and own tours are kept.</summary>
public interface IActiveFiltersStore
{
    SavedFilterChoices Saved { get; }

    void Save(SavedFilterChoices saved);
}
