using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Domain.Flight;

/// <summary>One reading of the sim, once a second.</summary>
public sealed record FlightReading(
    double Latitude,
    double Longitude,
    double AltitudeFeet,
    double HeightAboveGroundFeet,
    double HeadingDegrees,
    double TrackDegrees,
    double SpeedKnots,
    bool OnGround)
{
    private const double SecondsPerHour = 3600;

    public LatLon Position => new(Latitude, Longitude);

    internal Sighting See(LatLon spot) => new(this, spot);

    /// <summary>Where you will be when you fly straight on.</summary>
    internal FlightReading After(double seconds)
    {
        var (latitude, longitude) = EarthMath.Project(Position, TrackDegrees, SpeedKnots * seconds / SecondsPerHour);
        return this with { Latitude = latitude, Longitude = longitude };
    }

    /// <summary>The closest corner of a point, a line or an outline.</summary>
    internal Sighting SeeClosest(IReadOnlyList<LatLon> points) =>
        new(this, EarthMath.ClosestCorner(Position, points), isOverIt: EarthMath.Inside(Position, points));

    /// <summary>The nearest point of a place with one or more shapes on the map.</summary>
    internal Sighting SeeNearest(IEnumerable<IReadOnlyList<LatLon>> shapes) =>
        shapes.Select(points => See(EarthMath.NearestPoint(Position, points))).MinBy(seen => seen.DistanceNm)!;

    /// <summary>
    /// The sim's magnetic variation here (east positive), to turn true directions into the magnetic headings your instruments show.
    /// Null when the sim did not say (recorded flights, the demo).
    /// </summary>
    public double? MagneticVariationDegrees { get; init; }

    /// <summary>
    /// The heading to fly to get to a spot in this true direction, as a pilot reads it: magnetic, three digits ("318°"); true when the
    /// variation is unknown, marked T ("320°T").
    /// </summary>
    public string HeadingToFly(double trueBearing)
    {
        if (MagneticVariationDegrees is not { } variation)
        {
            return $"{Hdg(trueBearing):000}°T";
        }

        return $"{Hdg(trueBearing - EarthMath.AngleDifference(variation, 0)):000}°";

        static int Hdg(double degrees)
        {
            var whole = (int)Math.Round(((degrees % 360) + 360) % 360);
            return whole == 0 ? 360 : whole;
        }
    }

    /// <summary>
    /// Flying along. Otherwise (on the ground, or slow) track and course mean nothing, so lookups and lists
    /// look all around you instead of ahead.
    /// </summary>
    public bool IsMoving(GuideSettings settings) => SpeedKnots >= settings.MinSpeedKnots && !OnGround;
}
