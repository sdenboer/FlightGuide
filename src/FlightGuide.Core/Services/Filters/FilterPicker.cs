using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.Filters;

/// <summary>What you can do with filters and tours on the page.</summary>
public sealed class FilterPicker(FilterCatalog catalog, IActiveFiltersStore store, ActivityLog log, ISelectedFilters choices)
{
    public FilterListing Listing() => ListingWith(problem: null);

    /// <summary>The id of the picked step of Fame.</summary>
    public string Fame => catalog.FameOf(store.Saved).Id;

    public FilterListing PickTour(string tourId)
    {
        var saved = store.Saved;
        if (catalog.IsPickable(tourId, saved))
        {
            store.Save(saved with { Tour = tourId });
            log.Write($"Tour: {choices.Current.TourFocus}");
        }

        return Listing();
    }

    /// <summary>Makes a tour of your own, or changes one (<paramref name="oldName"/>), and picks it. A problem comes back in the listing.</summary>
    public FilterListing SaveTour(string name, IReadOnlyDictionary<string, bool> ticks, string focus, string? oldName)
    {
        var saved = store.Saved;
        var tidyName = FilterCatalog.Tidy(name);
        var problem = ProblemWithName(tidyName, saved, oldName);
        if (problem is not null)
        {
            return ListingWith(problem);
        }

        var mine = saved.MyTours.Where(tour => tour.Key != oldName).ToDictionary(tour => tour.Key, tour => tour.Value);
        var tidyFocus = FilterCatalog.Tidy(focus);
        mine[tidyName] = new CustomTour(tidyFocus, catalog.Defaults().ToDictionary(tick => tick.Key, tick => ticks.GetValueOrDefault(tick.Key)));
        store.Save(saved with { Tour = FilterCatalog.MyTourPrefix + tidyName, MyTours = mine });
        log.Write($"Tour saved: {choices.Current.TourFocus}");
        return Listing();
    }

    public FilterListing DeleteTour(string name)
    {
        var saved = store.Saved;
        if (saved.MyTours.ContainsKey(name))
        {
            var mine = saved.MyTours.Where(tour => tour.Key != name).ToDictionary(tour => tour.Key, tour => tour.Value);
            var wasPicked = saved.Tour == FilterCatalog.MyTourPrefix + name;
            store.Save(saved with { Tour = wasPicked ? catalog.DefaultTour : saved.Tour, MyTours = mine });
        }

        return Listing();
    }

    public FilterListing SetFame(string step)
    {
        if (catalog.FameSteps.Any(known => known.Id == step))
        {
            store.Save(store.Saved with { Fame = step });
        }

        return Listing();
    }

    /// <summary>What you want the guide to focus on, on top of the tour's own focus. Empty clears it.</summary>
    public FilterListing SetExtraFocus(string focus)
    {
        var tidy = FilterCatalog.Tidy(focus);
        store.Save(store.Saved with { ExtraFocus = tidy.Length > 0 ? tidy : null });
        log.Write($"Tour: {choices.Current.TourFocus}");
        return Listing();
    }

    private string? ProblemWithName(string name, SavedFilterChoices saved, string? oldName)
    {
        if (name.Length == 0)
        {
            return "Give your tour a name.";
        }

        var taken = catalog.Tours.Select(tour => tour.Label).Concat(saved.MyTours.Keys.Where(mine => mine != oldName));
        return taken.Any(other => string.Equals(other, name, StringComparison.CurrentCultureIgnoreCase))
            ? $"There is already a tour called {name}."
            : null;
    }

    private FilterListing ListingWith(string? problem)
    {
        var saved = store.Saved;
        var tours = catalog.Tours.Select(tour => new ListedTour(tour.Id, tour.Label, tour.Focus, Fits: tour.Tags is null ? null : true))
            .Concat(saved.MyTours.OrderBy(tour => tour.Key, StringComparer.CurrentCultureIgnoreCase)
                .Select(tour => new ListedTour(FilterCatalog.MyTourPrefix + tour.Key, tour.Key, tour.Value.Focus, Mine: true)))
            .ToList();
        var ticks = tours.Select(tour => tour.Id).Concat([FilterCatalog.EveryDefault, FilterCatalog.NothingTicked])
            .ToDictionary(id => id, id => (IReadOnlyList<string>)catalog.TicksOf(id, saved)!.Where(tick => tick.Value).Select(tick => tick.Key).ToList());
        return new FilterListing(
            catalog.MapFilters.Select(filter => new ListedMapFilter(filter.Id, filter.Label, filter.Group, filter.Tags.Select(tag => $"{tag.Key}={tag.Value}").ToList())).ToList(),
            catalog.WikipediaFilters.Where(filter => !filter.Broad).Select(filter => new ListedWikipediaFilter(filter.Id, filter.Label, filter.Types)).ToList(),
            catalog.PickedTour(saved),
            tours,
            ticks,
            catalog.FameOf(saved).Id,
            catalog.FameSteps.Select(step => new ListedFameStep(step.Id, step.Label, step.MinimumScore, step.MapWithoutArticle)).ToList(),
            problem,
            saved.ExtraFocus ?? "");
    }
}
