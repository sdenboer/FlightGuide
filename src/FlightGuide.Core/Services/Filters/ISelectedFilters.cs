using FlightGuide.Core.Domain.Filters;

namespace FlightGuide.Core.Services.Filters;

/// <summary>Which kinds of places you switched on: the ticks of the tour you picked, and how famous a place must be.</summary>
public interface ISelectedFilters
{
    ActiveFilters Current { get; }
}
