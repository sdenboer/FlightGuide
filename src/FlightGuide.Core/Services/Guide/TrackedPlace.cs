using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Guide;

/// <summary>A place the lookups found, with how close you have come to it so far (for "passed").</summary>
internal sealed class TrackedPlace(Place place)
{
    public Place Place { get; } = place;

    public double? ClosestNm { get; private set; }

    public double? ClosestAtSeconds { get; private set; }

    /// <summary>The same place, found again by a later lookup.</summary>
    public TrackedPlace FoundAgain(Place place) => new(place) { ClosestNm = ClosestNm, ClosestAtSeconds = ClosestAtSeconds };

    public void RememberClosest(double distanceNm, double nowSeconds)
    {
        if (ClosestNm is null || distanceNm < ClosestNm)
        {
            (ClosestNm, ClosestAtSeconds) = (distanceNm, nowSeconds);
        }
    }
}
