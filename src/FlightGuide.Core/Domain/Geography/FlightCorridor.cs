namespace FlightGuide.Core.Domain.Geography;

/// <summary>A band along a path (a list of corners): everything within this distance of it.</summary>
public sealed class FlightCorridor
{
    private readonly double cosLatitude;
    private readonly double radiusNm;
    private readonly List<(EarthMath.FlatPoint From, EarthMath.FlatPoint To)> pieces;
    private readonly double southEdge;
    private readonly double northEdge;

    public FlightCorridor(IReadOnlyList<LatLon> path, double radiusNm)
    {
        this.radiusNm = radiusNm;
        // A flat map in nautical miles, fine for these distances.
        cosLatitude = Math.Cos(EarthMath.Radians(path[0].Latitude));
        pieces = EarthMath.Pieces(path.Select(Flatten).ToList());
        southEdge = path.Min(corner => Flatten(corner).Y) - radiusNm - EarthMath.RoundingSlackNm;
        northEdge = path.Max(corner => Flatten(corner).Y) + radiusNm + EarthMath.RoundingSlackNm;
    }

    /// <summary>Is any of these points within the band?</summary>
    public bool Touches(IEnumerable<LatLon> points) => points.Any(point => IsInTheBand(Flatten(point)));

    private bool IsInTheBand(EarthMath.FlatPoint point)
    {
        if (point.Y < southEdge || point.Y > northEdge)
        {
            return false;                                      // most of a huge island: no need to measure it
        }

        // A loop, because a lambda here would make an object for every point.
        foreach (var piece in pieces)
        {
            if (EarthMath.DistanceToPiece(point, piece.From, piece.To) <= radiusNm)
            {
                return true;
            }
        }

        return false;
    }

    private EarthMath.FlatPoint Flatten(LatLon point) => new(
        point.Longitude * EarthMath.NauticalMilesPerDegree * cosLatitude, point.Latitude * EarthMath.NauticalMilesPerDegree);
}
