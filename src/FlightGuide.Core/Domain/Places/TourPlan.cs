namespace FlightGuide.Core.Domain.Places;

/// <summary>A tour the guide proposes: the stops in the order to fly them, and the same places as picks for when you say yes.</summary>
public sealed record TourPlan(IReadOnlyList<ListedPlace> Stops, IReadOnlyList<PickedPlace> Picks)
{
    public static TourPlan Empty { get; } = new([], []);
}
