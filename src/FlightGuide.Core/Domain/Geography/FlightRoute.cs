namespace FlightGuide.Core.Domain.Geography;

/// <summary>The line of a flight plan. It can be thousands of miles long, so everything is measured on the globe and not on a flat map.</summary>
public sealed class FlightRoute
{
    /// <summary>A box around a long diagonal leg would be mostly far from it.</summary>
    private const double LongestPieceNm = 50;

    private readonly List<Leg> legs = [];

    /// <param name="points">In the order you fly them, at least two.</param>
    public FlightRoute(IReadOnlyList<LatLon> points)
    {
        Points = points;
        foreach (var (from, to) in points.Zip(points.Skip(1)))
        {
            var leg = new Leg(from, to, StartsAtNm: LengthNm, EarthMath.DistanceNm(from, to));
            legs.Add(leg);
            LengthNm += leg.LengthNm;
        }
    }

    public IReadOnlyList<LatLon> Points { get; }

    public double LengthNm { get; }

    /// <summary>How far along the route the closest spot of its line is, or null when that is farther away than this. Of equally close spots the first.</summary>
    public double? AlongNm(LatLon spot, double withinNm)
    {
        var spots = legs.Select(leg => leg.ClosestTo(spot)).ToList();
        var leastAwayNm = spots.Min(found => found.AwayNm);
        var closest = spots.First(found => found.AwayNm <= leastAwayNm + EarthMath.RoundingSlackNm);
        return closest.AwayNm <= withinNm ? closest.AlongNm : null;
    }

    /// <summary>How far along the route the plane is.</summary>
    /// <param name="next">The place in <see cref="Points"/> of the point you fly to. Null when it is not known: then the closest spot counts.</param>
    public double ProgressNm(LatLon plane, int? next) => next switch
    {
        null => AlongNm(plane, double.PositiveInfinity)!.Value,
        <= 0 => 0,
        { } point => legs[Math.Min(point, legs.Count) - 1].ClosestTo(plane).AlongNm,
    };

    /// <summary>Boxes that together hold everything within this distance of the line.</summary>
    public IEnumerable<MapBox> BoxesAround(double distanceNm)
    {
        foreach (var leg in legs)
        {
            var pieces = Math.Max(1, (int)Math.Ceiling(leg.LengthNm / LongestPieceNm));
            for (var piece = 0; piece < pieces; piece++)
            {
                yield return EarthMath.BoxAround([leg.At((double)piece / pieces), leg.At((double)(piece + 1) / pieces)], distanceNm);
            }
        }
    }

    private sealed record Leg(LatLon From, LatLon To, double StartsAtNm, double LengthNm)
    {
        private readonly double bearing = EarthMath.Bearing(From, To);

        public LatLon At(double share) => EarthMath.Project(From, bearing, share * LengthNm);

        /// <summary>The spot of this leg that is closest: how far away it is, and how far along the whole route.</summary>
        public (double AwayNm, double AlongNm) ClosestTo(LatLon spot)
        {
            var angle = EarthMath.DistanceNm(From, spot) / EarthMath.EarthRadiusNm;
            var turn = EarthMath.Radians(EarthMath.Bearing(From, spot) - bearing);
            var alongLeg = Math.Atan2(Math.Sin(angle) * Math.Cos(turn), Math.Cos(angle)) * EarthMath.EarthRadiusNm;
            if (alongLeg <= 0)
            {
                return (EarthMath.DistanceNm(From, spot), StartsAtNm);
            }

            if (alongLeg >= LengthNm)
            {
                return (EarthMath.DistanceNm(To, spot), StartsAtNm + LengthNm);
            }

            var away = Math.Abs(Math.Asin(Math.Sin(angle) * Math.Sin(turn))) * EarthMath.EarthRadiusNm;
            return (away, StartsAtNm + alongLeg);
        }
    }
}
