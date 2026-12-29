using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Domain.Filters;

namespace FlightGuide.Core.Services.Filters;

/// <summary>What your saved choices make of the catalog: the ticks, the tour focus and the fame bar.</summary>
public sealed class SelectedFilters(FilterCatalog catalog, IActiveFiltersStore store) : ISelectedFilters
{
    private SavedFilterChoices? resolvedFrom;
    private ActiveFilters? resolved;

    public ActiveFilters Current
    {
        get
        {
            var saved = store.Saved;
            if (!ReferenceEquals(saved, resolvedFrom))
            {
                resolved = catalog.Resolve(saved);
                resolvedFrom = saved;
            }

            return resolved!;
        }
    }
}
