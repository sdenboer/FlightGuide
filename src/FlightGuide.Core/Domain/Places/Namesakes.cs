using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Core.Domain.Places;

/// <summary>When two places of the same name are the same place.</summary>
public static class Namesakes
{
    /// <summary>Farther apart than this they are different places.</summary>
    public const double NamesakeNm = 5;

    public static bool AreSamePlace(LatLon spot, IReadOnlyList<LatLon> points) => IsLine(points) || EarthMath.DistanceToShape(spot, points) <= NamesakeNm;

    /// <summary>A river, a road or a ridge: the one spot that stands for it can be far away.</summary>
    private static bool IsLine(IReadOnlyList<LatLon> points) => points.Count > 1 && points[0] != points[^1];
}
