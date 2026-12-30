namespace FlightGuide.Core.Domain.Geography;

/// <summary>Distances, directions and shapes on the globe. Distances are in nautical miles, angles in degrees.</summary>
public static class EarthMath
{
    public const double EarthRadiusNm = 3440.065;
    public const double FeetPerMetre = 3.2808;
    public const double FeetPerNm = 6076.12;

    internal const double NauticalMilesPerDegree = 60;
    /// <summary>More than a full sum can be off by rounding, so skipping the far parts of an outline never changes the answer.</summary>
    internal const double RoundingSlackNm = 0.001;

    private const double HorizonFactor = 1.17;
    private const double OnTheLineNm = 0.15;
    private static readonly double[] CompassPointsDegrees = [0, 90, 180, 270];

    private static readonly string[] CompassNames =
    [
        "north", "north-northeast", "northeast", "east-northeast", "east", "east-southeast", "southeast",
        "south-southeast", "south", "south-southwest", "southwest", "west-southwest", "west", "west-northwest",
        "northwest", "north-northwest",
    ];

    /// <summary>A point on a flat map, in nautical miles.</summary>
    internal readonly record struct FlatPoint(double X, double Y);

    /// <summary>Great-circle distance.</summary>
    public static double DistanceNm(LatLon from, LatLon to)
    {
        var fromLatitude = Radians(from.Latitude);
        var toLatitude = Radians(to.Latitude);
        var latitudeChange = toLatitude - fromLatitude;
        var longitudeChange = Radians(to.Longitude - from.Longitude);
        var a = Math.Pow(Math.Sin(latitudeChange / 2), 2)
                + Math.Cos(fromLatitude) * Math.Cos(toLatitude) * Math.Pow(Math.Sin(longitudeChange / 2), 2);
        return 2 * EarthRadiusNm * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
    }

    /// <summary>True bearing from one point to another, 0 to 360.</summary>
    public static double Bearing(LatLon from, LatLon to)
    {
        var fromLatitude = Radians(from.Latitude);
        var toLatitude = Radians(to.Latitude);
        var longitudeChange = Radians(to.Longitude - from.Longitude);
        var y = Math.Sin(longitudeChange) * Math.Cos(toLatitude);
        var x = Math.Cos(fromLatitude) * Math.Sin(toLatitude)
                - Math.Sin(fromLatitude) * Math.Cos(toLatitude) * Math.Cos(longitudeChange);
        return Modulo(Degrees(Math.Atan2(y, x)) + 360, 360);
    }

    /// <summary>The point that lies this far from here along a bearing.</summary>
    public static LatLon Project(LatLon from, double bearingDegrees, double distanceNm)
    {
        var latitude = Radians(from.Latitude);
        var longitude = Radians(from.Longitude);
        var bearing = Radians(bearingDegrees);
        var angle = distanceNm / EarthRadiusNm;
        var newLatitude = Math.Asin(Math.Sin(latitude) * Math.Cos(angle)
                                    + Math.Cos(latitude) * Math.Sin(angle) * Math.Cos(bearing));
        var newLongitude = longitude + Math.Atan2(
            Math.Sin(bearing) * Math.Sin(angle) * Math.Cos(latitude),
            Math.Cos(angle) - Math.Sin(latitude) * Math.Sin(newLatitude));
        return new LatLon(Degrees(newLatitude), Modulo(Degrees(newLongitude) + 540, 360) - 180);
    }

    /// <summary>Signed smallest difference a - b, from -180 to 180.</summary>
    public static double AngleDifference(double a, double b) => Modulo(a - b + 540, 360) - 180;

    /// <summary>Degrees relative to the nose as a clock position: 12 ahead, 3 right, 6 behind, 9 left.</summary>
    public static int ClockPosition(double relativeDegrees)
    {
        var hour = (int)Math.Round(Modulo(relativeDegrees, 360) / 30) % 12;
        return hour == 0 ? 12 : hour;
    }

    public static string Compass(double degrees)
    {
        var index = (int)Math.Round(Modulo(degrees, 360) / 22.5) % CompassNames.Length;
        return CompassNames[index];
    }

    /// <summary>How far you can see to the horizon from this height, with normal refraction.</summary>
    public static double HorizonNm(double heightFeet) => HorizonFactor * Math.Sqrt(Math.Max(0.0, heightFeet));

    /// <summary>
    /// Where a feature comes closest to a straight line ahead of the plane, or null when it doesn't.
    /// For a river, this is where it crosses your path.
    /// </summary>
    public static PassingPoint? LineHit(
        LatLon plane, double lineBearingDegrees, IEnumerable<LatLon> points, double maxAlongNm, double maxWidthNm,
        double minAlongNm = 0.0)
    {
        var bearing = Radians(lineBearingDegrees);
        var (sinBearing, cosBearing) = (Math.Sin(bearing), Math.Cos(bearing));
        var cosLatitude = Math.Cos(Radians(plane.Latitude));
        PassingPoint? best = null;
        foreach (var point in points)
        {
            // Flat east and north offsets are accurate enough within about 30 nm.
            var east = Radians(point.Longitude - plane.Longitude) * cosLatitude * EarthRadiusNm;
            var north = Radians(point.Latitude - plane.Latitude) * EarthRadiusNm;
            var along = east * sinBearing + north * cosBearing;
            var sideways = east * cosBearing - north * sinBearing;
            var isCloserToTheLine = best is null || Math.Abs(sideways) < Math.Abs(best.Value.SidewaysNm);
            if (along > minAlongNm && along <= maxAlongNm && Math.Abs(sideways) <= maxWidthNm && isCloserToTheLine)
            {
                best = new PassingPoint(along, sideways);
            }
        }

        return best;
    }

    public static string SideText(double sidewaysNm)
    {
        if (Math.Abs(sidewaysNm) < OnTheLineNm)
        {
            return "on the line";
        }

        return $"{GuideBookNumbers.OneDecimal(Math.Abs(sidewaysNm))} nm {(sidewaysNm > 0 ? "right" : "left")}";
    }

    /// <summary>Nautical miles from a point to a place: a point, a line (road, river) or an outline (lake, forest).</summary>
    public static double DistanceToShape(LatLon from, IReadOnlyList<LatLon> shape)
    {
        if (Inside(from, shape))
        {
            return 0.0;
        }

        // A flat map in nautical miles around the point.
        var cosLatitude = Math.Cos(Radians(from.Latitude));
        if (shape.Count == 1)
        {
            return DistanceToFlatPiece(shape[0], shape[0]);
        }

        var closestNm = double.PositiveInfinity;
        for (var i = 1; i < shape.Count; i++)
        {
            if (!IsTooFarNorthOrSouth(from, shape[i - 1], shape[i], closestNm))
            {
                closestNm = Math.Min(closestNm, DistanceToFlatPiece(shape[i - 1], shape[i]));
            }
        }

        return closestNm;

        double DistanceToFlatPiece(LatLon start, LatLon end) => DistanceToPiece(new FlatPoint(0, 0), Flatten(start), Flatten(end));

        FlatPoint Flatten(LatLon corner) => new(
            (corner.Longitude - from.Longitude) * NauticalMilesPerDegree * cosLatitude,
            (corner.Latitude - from.Latitude) * NauticalMilesPerDegree);
    }

    /// <summary>The point of this shape (its corners and the lines between them) that is closest; the place itself when it is inside.</summary>
    public static LatLon NearestPoint(LatLon from, IReadOnlyList<LatLon> shape)
    {
        if (shape.Count == 1)
        {
            return shape[0];
        }

        if (Inside(from, shape))
        {
            return from;
        }

        var cosLatitude = Math.Cos(Radians(from.Latitude));
        var (nearest, nearestNm) = (shape[0], double.PositiveInfinity);
        for (var i = 1; i < shape.Count; i++)
        {
            if (IsTooFarNorthOrSouth(from, shape[i - 1], shape[i], nearestNm))
            {
                continue;
            }

            var point = NearestOnPiece(from, cosLatitude, shape[i - 1], shape[i]);
            var distanceNm = DistanceNm(from, point);
            if (distanceNm < nearestNm)
            {
                (nearest, nearestNm) = (point, distanceNm);
            }
        }

        return nearest;
    }

    private static LatLon NearestOnPiece(LatLon from, double cosLatitude, LatLon start, LatLon end)
    {
        var (x, y) = ((start.Longitude - from.Longitude) * cosLatitude, start.Latitude - from.Latitude);
        var (dx, dy) = ((end.Longitude - start.Longitude) * cosLatitude, end.Latitude - start.Latitude);
        var share = dx == 0 && dy == 0 ? 0 : Math.Clamp(-((x * dx) + (y * dy)) / ((dx * dx) + (dy * dy)), 0, 1);
        return new LatLon(start.Latitude + (share * (end.Latitude - start.Latitude)), start.Longitude + (share * (end.Longitude - start.Longitude)));
    }

    /// <summary>The corner that is closest; of equally close ones the southernmost, then the westernmost.</summary>
    public static LatLon ClosestCorner(LatLon from, IReadOnlyList<LatLon> shape)
    {
        var closest = shape[0];
        var closestNm = DistanceNm(from, closest);
        for (var i = 1; i < shape.Count; i++)
        {
            var corner = shape[i];
            if (IsTooFarNorthOrSouth(from, corner, corner, closestNm))
            {
                continue;
            }

            var distanceNm = DistanceNm(from, corner);
            if ((distanceNm, corner.Latitude, corner.Longitude).CompareTo((closestNm, closest.Latitude, closest.Longitude)) < 0)
            {
                (closest, closestNm) = (corner, distanceNm);
            }
        }

        return closest;
    }

    /// <summary>
    /// Is the piece between these corners farther away than this by its latitude alone? Then it needs no full sum: that saves most of the
    /// work for a huge island.
    /// </summary>
    private static bool IsTooFarNorthOrSouth(LatLon from, LatLon start, LatLon end, double thanNm)
    {
        var degreesNorth = Math.Min(start.Latitude, end.Latitude) - from.Latitude;
        var degreesSouth = from.Latitude - Math.Max(start.Latitude, end.Latitude);
        return Math.Max(degreesNorth, degreesSouth) * NauticalMilesPerDegree > thanNm + RoundingSlackNm;
    }

    /// <summary>Is the point inside this outline? Only closed outlines (first point equals last point) count.</summary>
    public static bool Inside(LatLon point, IReadOnlyList<LatLon> outline)
    {
        if (outline.Count < 4 || outline[0] != outline[^1])
        {
            return false;
        }

        var inside = false;
        for (var i = 0; i < outline.Count - 1; i++)
        {
            var (from, to) = (outline[i], outline[i + 1]);
            var crossesLatitude = (from.Latitude > point.Latitude) != (to.Latitude > point.Latitude);
            if (crossesLatitude && point.Longitude < (to.Longitude - from.Longitude) * (point.Latitude - from.Latitude)
                / (to.Latitude - from.Latitude) + from.Longitude)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    /// <summary>A box that reaches this far beyond all these points.</summary>
    public static MapBox BoxAround(IEnumerable<LatLon> points, double radiusNm)
    {
        var edges = points.SelectMany(point => CompassPointsDegrees.Select(bearing => Project(point, bearing, radiusNm))).ToList();
        return new MapBox(
            edges.Min(edge => edge.Latitude), edges.Max(edge => edge.Latitude),
            edges.Min(edge => edge.Longitude), edges.Max(edge => edge.Longitude));
    }

    internal static double DistanceToPiece(FlatPoint point, FlatPoint from, FlatPoint to)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var share = dx == 0 && dy == 0
            ? 0.0
            : Math.Clamp(((point.X - from.X) * dx + (point.Y - from.Y) * dy) / (dx * dx + dy * dy), 0.0, 1.0);
        return Math.Sqrt(Math.Pow(point.X - from.X - share * dx, 2) + Math.Pow(point.Y - from.Y - share * dy, 2));
    }

    /// <summary>The straight pieces between corners. A single point is a piece of length 0.</summary>
    internal static List<(FlatPoint From, FlatPoint To)> Pieces(List<FlatPoint> corners)
    {
        if (corners.Count == 1)
        {
            return [(corners[0], corners[0])];
        }

        return corners.Zip(corners.Skip(1)).ToList();
    }

    internal static double Modulo(double value, double divisor) => (value % divisor + divisor) % divisor;

    internal static double Radians(double degrees) => degrees * Math.PI / 180;

    private static double Degrees(double radians) => radians * 180 / Math.PI;
}
