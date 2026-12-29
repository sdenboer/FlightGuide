using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Sim;

/// <summary>
/// What a demo flight flies: a loop, so the last point is the first one again. The height above the ground is a typical one for the
/// area and stays the same all the way: the demo knows no terrain.
/// </summary>
internal sealed record DemoRoute(
    string Name, double SpeedKnots, double AltitudeFeet, double HeightAboveGroundFeet, IReadOnlyList<LatLon> Points);
