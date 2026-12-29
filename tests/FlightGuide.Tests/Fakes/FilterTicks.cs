using FlightGuide.Core.Domain.Filters;

namespace FlightGuide.Tests.Fakes;

/// <summary>The choices of a tour of your own, with the default ticks and these changes.</summary>
internal static class FilterTicks
{
    public static ActiveFilters Default(params (string FilterId, bool On)[] changes)
    {
        var ticks = TempData.Catalog.Defaults().ToDictionary(tick => tick.Key, tick => tick.Value);
        foreach (var (filterId, on) in changes)
        {
            ticks[filterId] = on;
        }

        var saved = new SavedFilterChoices("my:Test", "everything", new Dictionary<string, CustomTour> { ["Test"] = new("", ticks) });
        return TempData.Catalog.Resolve(saved);
    }
}
