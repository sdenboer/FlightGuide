using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Core.Domain.Flight;

/// <summary>A spot as it is seen from the plane: how far away, and in which direction.</summary>
/// <param name="isOverIt">The plane is inside the outline of the place, however far this corner of it is.</param>
internal sealed class Sighting(FlightReading plane, LatLon spot, bool isOverIt = false)
{
    private const double MinutesPerHour = 60;
    private const double RightBelowNm = 0.1;

    public LatLon Spot => spot;

    public double DistanceNm { get; } = EarthMath.DistanceNm(plane.Position, spot);

    /// <summary>The true direction from the plane, 0 to 360.</summary>
    public double Bearing { get; } = EarthMath.Bearing(plane.Position, spot);

    /// <summary>The clock position: 12 is off the nose.</summary>
    public int Clock => EarthMath.ClockPosition(Bearing - plane.HeadingDegrees);

    public bool IsRightBelow => isOverIt || DistanceNm < RightBelowNm;

    /// <summary>The side of the plane in words, from the exact direction: see <see cref="Sides"/>.</summary>
    public string Side => IsRightBelow ? Sides.RightBelow : Sides.Of(Bearing - plane.HeadingDegrees);

    public string Compass => EarthMath.Compass(Bearing);

    public string HeadingToFly => plane.HeadingToFly(Bearing);

    /// <summary>At the speed the plane has now.</summary>
    public double MinutesToGetThere => DistanceNm / plane.SpeedKnots * MinutesPerHour;

    /// <summary>Within this angle of where the nose points, left or right.</summary>
    public bool IsOffTheNose(double withinDegrees) => Math.Abs(EarthMath.AngleDifference(Bearing, plane.HeadingDegrees)) <= withinDegrees;

    /// <summary>Within this angle of where the plane is going, left or right.</summary>
    public bool IsAlongTheTrack(double withinDegrees) => Math.Abs(EarthMath.AngleDifference(Bearing, plane.TrackDegrees)) <= withinDegrees;
}
