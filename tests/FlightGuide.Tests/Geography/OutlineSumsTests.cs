using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.Guide;

namespace FlightGuide.Tests.Geography;

/// <summary>
/// The sums over an outline, which the app does every second for each place around you: exactly the same answers as the simple way of
/// working out every point, all over the world, and without making an object for each point of a huge island.
/// </summary>
public class OutlineSumsTests
{
    private const int Seed = 20261225;
    private const int Outlines = 3000;
    private const int PointsOfABigIsland = 20_000;

    /// <summary>
    /// The smallest object takes 24 bytes, so one for every point is ten times this. Not lower: after a run of the garbage collector .NET can
    /// count up to 8 kB that nobody asked for.
    /// </summary>
    private const long FarLessThanAnObjectForEveryPoint = PointsOfABigIsland * 24 / 10;

    [Fact]
    public void The_closest_corner_is_the_same_as_when_every_corner_is_seen() => Compare((plane, points) =>
    {
        var expected = points.Select(point => plane.See(point)).MinBy(seen => (seen.DistanceNm, seen.Spot.Latitude, seen.Spot.Longitude))!;

        var seen = plane.SeeClosest(points);

        Assert.Equal((expected.Spot, expected.DistanceNm, expected.Bearing), (seen.Spot, seen.DistanceNm, seen.Bearing));
        Assert.Equal(expected.DistanceNm < 0.1 || EarthMath.Inside(plane.Position, points), seen.IsRightBelow);
    });

    [Fact]
    public void The_nearest_point_is_the_same_as_when_every_piece_is_measured() => Compare((plane, points) =>
        Assert.Equal(NearestPointTheSimpleWay(plane.Position, points), EarthMath.NearestPoint(plane.Position, points)));

    [Fact]
    public void The_distance_is_the_same_as_when_every_piece_is_measured() => Compare((plane, points) =>
        Assert.Equal(DistanceTheSimpleWay(plane.Position, points), EarthMath.DistanceToShape(plane.Position, points)));

    [Fact]
    public void The_band_touches_the_same_outlines_as_when_every_point_is_measured() => Compare((plane, points) =>
    {
        LatLon[] path = [EarthMath.Project(plane.Position, plane.TrackDegrees, 20), plane.Position, EarthMath.Project(plane.Position, plane.TrackDegrees + 60, 20)];

        Assert.Equal(TouchesTheSimpleWay(path, 2.7, points), new FlightCorridor(path, 2.7).Touches(points));
    });

    [Theory]
    [InlineData("closest corner")]
    [InlineData("nearest point")]
    [InlineData("distance")]
    [InlineData("band")]
    [InlineData("line ahead")]
    public void A_huge_island_makes_no_objects_for_its_points(string sum)
    {
        var island = Outline(new Random(Seed), new LatLon(70, -40), PointsOfABigIsland, 300);
        var plane = Plane(new LatLon(60, -40), 0);
        var band = new FlightCorridor([plane.Position], 5);
        Action work = sum switch
        {
            "closest corner" => () => plane.SeeClosest(island),
            "nearest point" => () => EarthMath.NearestPoint(plane.Position, island),
            "distance" => () => EarthMath.DistanceToShape(plane.Position, island),
            "band" => () => band.Touches(island),
            _ => () => EarthMath.LineHit(plane.Position, 0, island, 10, 1),
        };
        work();                                                // the first time also loads the code

        var before = GC.GetAllocatedBytesForCurrentThread();
        work();

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, FarLessThanAnObjectForEveryPoint);
    }

    /// <summary>Points, lines and outlines of all sizes, near and far, on every latitude, across the date line and around the poles.</summary>
    private static void Compare(Action<FlightReading, IReadOnlyList<LatLon>> compare)
    {
        var random = new Random(Seed);
        for (var i = 0; i < Outlines; i++)
        {
            var latitude = i % 10 == 0 ? 89.9 : (random.NextDouble() * 178) - 89;
            var longitude = i % 7 == 0 ? 179.99 : (random.NextDouble() * 360) - 180;
            var plane = Plane(new LatLon(latitude, longitude), random.NextDouble() * 360);
            var middle = EarthMath.Project(plane.Position, random.NextDouble() * 360, random.NextDouble() * 60);
            var points = Outline(random, middle, 1 + random.Next(60), Math.Pow(10, (random.NextDouble() * 3) - 1));
            if (i % 5 == 0)
            {
                points = [.. points.Select(point => point.Rounded())];         // equal corners, and corners that are equally far
            }

            compare(plane, points);
        }
    }

    private static FlightReading Plane(LatLon at, double track) => new(at.Latitude, at.Longitude, 2500, 2500, track, track, 110, OnGround: false);

    /// <summary>One point, an open line of two or three, or a closed outline with a ragged edge.</summary>
    private static List<LatLon> Outline(Random random, LatLon middle, int corners, double radiusNm)
    {
        var points = Enumerable.Range(0, corners)
            .Select(i => EarthMath.Project(middle, 360.0 * i / corners, radiusNm * (0.5 + random.NextDouble()))).ToList();
        return corners <= 3 ? points : [.. points, points[0]];
    }

    private static LatLon NearestPointTheSimpleWay(LatLon from, IReadOnlyList<LatLon> shape)
    {
        if (shape.Count == 1 || EarthMath.Inside(from, shape))
        {
            return shape.Count == 1 ? shape[0] : from;
        }

        var cosLatitude = Math.Cos(EarthMath.Radians(from.Latitude));
        return Enumerable.Range(0, shape.Count - 1).Select(i =>
        {
            var (start, end) = (shape[i], shape[i + 1]);
            var (x, y) = ((start.Longitude - from.Longitude) * cosLatitude, start.Latitude - from.Latitude);
            var (dx, dy) = ((end.Longitude - start.Longitude) * cosLatitude, end.Latitude - start.Latitude);
            var share = dx == 0 && dy == 0 ? 0 : Math.Clamp(-((x * dx) + (y * dy)) / ((dx * dx) + (dy * dy)), 0, 1);
            return new LatLon(start.Latitude + (share * (end.Latitude - start.Latitude)), start.Longitude + (share * (end.Longitude - start.Longitude)));
        }).MinBy(point => EarthMath.DistanceNm(from, point));
    }

    private static double DistanceTheSimpleWay(LatLon from, IReadOnlyList<LatLon> shape)
    {
        if (EarthMath.Inside(from, shape))
        {
            return 0;
        }

        var cosLatitude = Math.Cos(EarthMath.Radians(from.Latitude));
        var corners = shape.Select(corner => new EarthMath.FlatPoint(
            (corner.Longitude - from.Longitude) * EarthMath.NauticalMilesPerDegree * cosLatitude,
            (corner.Latitude - from.Latitude) * EarthMath.NauticalMilesPerDegree)).ToList();
        return EarthMath.Pieces(corners).Min(piece => EarthMath.DistanceToPiece(new EarthMath.FlatPoint(0, 0), piece.From, piece.To));
    }

    private static bool TouchesTheSimpleWay(LatLon[] path, double radiusNm, IReadOnlyList<LatLon> points)
    {
        var cosLatitude = Math.Cos(EarthMath.Radians(path[0].Latitude));
        var pieces = EarthMath.Pieces(path.Select(Flatten).ToList());
        return points.Any(point => pieces.Any(piece => EarthMath.DistanceToPiece(Flatten(point), piece.From, piece.To) <= radiusNm));

        EarthMath.FlatPoint Flatten(LatLon point) => new(
            point.Longitude * EarthMath.NauticalMilesPerDegree * cosLatitude, point.Latitude * EarthMath.NauticalMilesPerDegree);
    }
}
