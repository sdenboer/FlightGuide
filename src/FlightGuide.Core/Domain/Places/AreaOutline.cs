namespace FlightGuide.Core.Domain.Places;

/// <summary>
/// The outline of an area on the globe: its bounding box and its polygons. A polygon is a list of rings (the outer ring first,
/// then holes), and a ring is a flat list of longitude, latitude, longitude, latitude and so on.
/// </summary>
public sealed record AreaOutline(
    double MinLatitude, double MinLongitude, double MaxLatitude, double MaxLongitude,
    IReadOnlyList<IReadOnlyList<IReadOnlyList<double>>> Polygons)
{
    public bool Contains(double latitude, double longitude)
    {
        var isInBox = MinLatitude <= latitude && latitude <= MaxLatitude && MinLongitude <= longitude && longitude <= MaxLongitude;
        return isInBox && Polygons.Any(polygon => IsInside(polygon, latitude, longitude));
    }

    /// <summary>Inside the outer ring and not in a hole: an odd number of rings around the point.</summary>
    private static bool IsInside(IReadOnlyList<IReadOnlyList<double>> polygon, double latitude, double longitude)
    {
        return polygon.Count(ring => IsInsideRing(ring, latitude, longitude)) % 2 == 1;
    }

    /// <summary>Ray casting: is the point inside this ring?</summary>
    private static bool IsInsideRing(IReadOnlyList<double> ring, double latitude, double longitude)
    {
        var inside = false;
        var (previousX, previousY) = (ring[^2], ring[^1]);
        for (var i = 0; i < ring.Count; i += 2)
        {
            var (x, y) = (ring[i], ring[i + 1]);
            var crossesLatitude = (y > latitude) != (previousY > latitude);
            if (crossesLatitude && longitude < (previousX - x) * (latitude - y) / (previousY - y) + x)
            {
                inside = !inside;
            }

            (previousX, previousY) = (x, y);
        }

        return inside;
    }
}
