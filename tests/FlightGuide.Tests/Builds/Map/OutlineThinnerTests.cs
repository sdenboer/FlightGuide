using FlightGuide.Builds.Map;
using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Tests.Builds.Map;

/// <summary>Long lines and outlines get fewer points in the map, without losing a part of the place.</summary>
public class OutlineThinnerTests
{
    private const int UnitsPerDegree = 10_000_000;
    private const double MostErrorNm = 0.02;

    /// <summary>A point this many nautical miles east and north of 36 N 112 W, near the Grand Canyon.</summary>
    private static (int Lat, int Lon) At(double eastNm, double northNm)
    {
        var latitude = 36 + (northNm / 60);
        var longitude = -112 + (eastNm / 60 / Math.Cos(latitude * Math.PI / 180));
        return ((int)Math.Round(latitude * UnitsPerDegree), (int)Math.Round(longitude * UnitsPerDegree));
    }

    private static LatLon LatLonOf((int Lat, int Lon) point) => new((double)point.Lat / UnitsPerDegree, (double)point.Lon / UnitsPerDegree);

    private static double FarthestFromNm(IEnumerable<(int Lat, int Lon)> points, List<(int Lat, int Lon)> kept)
    {
        var shape = kept.Select(LatLonOf).ToList();
        return points.Select(LatLonOf).Max(point => EarthMath.DistanceNm(point, EarthMath.NearestPoint(point, shape)));
    }

    [Fact]
    public void A_narrow_part_of_a_big_park_is_not_cut_off()
    {
        // 2,000 points along the border, and an arm of 8 nm that has only its two corners: every 13th point misses them.
        var border = Enumerable.Range(0, 1000).Select(i => At(i * 0.05, 0.3 * (i % 2))).ToList();
        (int Lat, int Lon)[] arm = [At(50, -8), At(50.5, -8)];
        var wayBack = Enumerable.Range(0, 1000).Select(i => At(50 - (i * 0.05), 20 + (0.3 * (i % 2))));
        List<(int Lat, int Lon)> park = [.. border, .. arm, .. wayBack, border[0]];

        var kept = OutlineThinner.Thin(park);

        Assert.Contains(arm[0], kept);
        Assert.Contains(arm[1], kept);
        Assert.Equal(kept[0], kept[^1]);                                     // still an outline
    }

    [Fact]
    public void Every_point_that_goes_was_close_to_the_line_that_stays()
    {
        var coast = Enumerable.Range(0, 5000).Select(i => At(i * 0.02, (3 * Math.Sin(i / 90.0)) + (0.4 * Math.Sin(i / 7.0)))).ToList();

        var kept = OutlineThinner.Thin(coast);

        Assert.InRange(FarthestFromNm(coast, kept), 0, MostErrorNm + 0.001);
        Assert.InRange(kept.Count, 2, coast.Count / 2);
        Assert.Equal((coast[0], coast[^1]), (kept[0], kept[^1]));
        Assert.Equal(kept, OutlineThinner.Thin(coast));
    }

    [Fact]
    public void A_straight_line_of_less_than_a_fifth_of_a_mile_needs_only_its_ends()
    {
        var road = Enumerable.Range(0, 1000).Select(i => (i, i)).ToList();

        Assert.Equal([(0, 0), (999, 999)], OutlineThinner.Thin(road));
    }

    [Fact]
    public void A_long_straight_line_keeps_a_point_every_fifth_of_a_mile()
    {
        var railway = Enumerable.Range(0, 1000).Select(i => At(0, i * 0.05)).ToList();

        var kept = OutlineThinner.Thin(railway).Select(LatLonOf).ToList();

        Assert.All(kept.Zip(kept.Skip(1)), gap => Assert.InRange(EarthMath.DistanceNm(gap.First, gap.Second), 0, 0.2));
        Assert.InRange(kept.Count, 250, 500);
    }

    [Fact]
    public void A_small_lake_with_many_points_keeps_its_shape()
    {
        const double radiusNm = 0.08;
        var shore = Enumerable.Range(0, 400).Select(i => i * 2 * Math.PI / 400).Select(angle => At(radiusNm * Math.Cos(angle), radiusNm * Math.Sin(angle))).ToList();
        List<(int Lat, int Lon)> lake = [.. shore, shore[0]];

        var kept = OutlineThinner.Thin(lake);

        Assert.InRange(FarthestFromNm(lake, kept), 0, radiusNm / 20);
        Assert.True(EarthMath.Inside(LatLonOf(At(0, 0)), [.. kept.Select(LatLonOf)]));
        Assert.InRange(kept.Count, 4, 100);
    }

    [Fact]
    public void A_short_line_keeps_every_point()
    {
        var castle = Enumerable.Range(0, 150).Select(i => (i, i * i)).ToList();

        Assert.Equal(castle, OutlineThinner.Thin(castle));
    }
}
