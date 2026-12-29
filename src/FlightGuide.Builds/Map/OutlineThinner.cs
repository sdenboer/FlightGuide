using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Builds.Map;

/// <summary>
/// Long lines and outlines keep only the points that matter (the Ramer-Douglas-Peucker algorithm): every point that goes was within
/// <see cref="MostErrorNm"/> of the line that stays (closer in a small place), so no part of a park or lake is cut off.
/// The first and the last point always stay, and there is a point at least every <see cref="MostGapNm"/>, as far as the line had them.
/// </summary>
internal static class OutlineThinner
{
    /// <summary>A line of up to this many points stays as it is.</summary>
    private const int ShortLinePoints = 150;

    /// <summary>Small next to the 0.1 nm that still counts as right below you.</summary>
    private const double MostErrorNm = 0.02;

    /// <summary>A small place keeps its shape too: the error is at most this share of its height or width, whichever is larger.</summary>
    private const double MostErrorShare = 0.02;

    /// <summary>The app looks at the closest point of a river or an outline, not at the lines between them: so that is never more than 0.1 nm along the line.</summary>
    private const double MostGapNm = 0.2;

    private const double MilesPerUnit = 60 / OsmPbf.UnitsPerDegree;

    /// <param name="points">In 1e-7 degrees.</param>
    public static List<(int Lat, int Lon)> Thin(List<(int Lat, int Lon)> points)
    {
        if (points.Count <= ShortLinePoints)
        {
            return points;
        }

        var mostErrorNm = Math.Min(MostErrorNm, MostErrorShare * SizeNm(points));
        var stays = new bool[points.Count];
        stays[0] = stays[^1] = true;
        var pieces = new Stack<(int First, int Last)>([(0, points.Count - 1)]);
        while (pieces.TryPop(out var piece))
        {
            if (PointToKeepBetween(points, piece.First, piece.Last, mostErrorNm) is { } index)
            {
                stays[index] = true;
                pieces.Push((piece.First, index));
                pieces.Push((index, piece.Last));
            }
        }

        return [.. points.Where((_, i) => stays[i])];
    }

    /// <summary>The height or the width of the box around it, whichever is larger.</summary>
    private static double SizeNm(List<(int Lat, int Lon)> points)
    {
        var (south, north) = (points.Min(point => point.Lat), points.Max(point => point.Lat));
        var (west, east) = (points.Min(point => point.Lon), points.Max(point => point.Lon));
        var height = ((double)north - south) * MilesPerUnit;
        var width = ((double)east - west) * MilesPerUnit * EastwardsShare(south);
        return Math.Max(height, width);
    }

    /// <summary>Null: these two points, with nothing between them, are good enough.</summary>
    private static int? PointToKeepBetween(List<(int Lat, int Lon)> points, int first, int last, double mostErrorNm)
    {
        if (last - first < 2)
        {
            return null;
        }

        var (farthest, distanceNm) = FarthestFromTheLine(points, first, last);
        if (distanceNm > mostErrorNm)
        {
            return farthest;
        }

        return EarthMath.DistanceNm(LatLonOf(points[first]), LatLonOf(points[last])) > MostGapNm ? (first + last) / 2 : null;
    }

    private static LatLon LatLonOf((int Lat, int Lon) point) => new(point.Lat / OsmPbf.UnitsPerDegree, point.Lon / OsmPbf.UnitsPerDegree);

    /// <summary>The point between these two that is farthest from the straight line between them.</summary>
    private static (int Index, double DistanceNm) FarthestFromTheLine(List<(int Lat, int Lon)> points, int first, int last)
    {
        var (farthest, mostNm) = (first, 0.0);
        for (var i = first + 1; i < last; i++)
        {
            var distanceNm = DistanceToLineNm(points[i], points[first], points[last]);
            if (distanceNm > mostNm)
            {
                (farthest, mostNm) = (i, distanceNm);
            }
        }

        return (farthest, mostNm);
    }

    /// <summary>On a flat map around the point.</summary>
    private static double DistanceToLineNm((int Lat, int Lon) point, (int Lat, int Lon) from, (int Lat, int Lon) to)
    {
        var eastwards = MilesPerUnit * EastwardsShare(point.Lat);
        var (x, y) = (((double)from.Lon - point.Lon) * eastwards, ((double)from.Lat - point.Lat) * MilesPerUnit);
        var (dx, dy) = (((double)to.Lon - from.Lon) * eastwards, ((double)to.Lat - from.Lat) * MilesPerUnit);
        var length = (dx * dx) + (dy * dy);
        var share = length == 0 ? 0 : Math.Clamp(-((x * dx) + (y * dy)) / length, 0, 1);
        var (nearestX, nearestY) = (x + (share * dx), y + (share * dy));
        return Math.Sqrt((nearestX * nearestX) + (nearestY * nearestY));
    }

    /// <summary>A degree of longitude is this share of a degree of latitude.</summary>
    private static double EastwardsShare(int latitude) => Math.Cos(latitude / OsmPbf.UnitsPerDegree * Math.PI / 180);
}
