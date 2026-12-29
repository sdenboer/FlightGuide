using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>The general direction and straightness of the last few minutes of flying.</summary>
internal sealed class CourseTracker
{
    private const double StraightnessBelowWhichYouAreManeuvering = 0.4;
    private const double ShortestPathNm = 0.05;
    private const int FewestPositionsForACourse = 3;

    private readonly Queue<(double Seconds, LatLon Position)> history = new();

    /// <summary>The general course in degrees, null when maneuvering or on the ground.</summary>
    public double? Course { get; private set; }

    public string Name { get; private set; } = "unknown";

    /// <summary>1.0 is straight, lower is winding. Null when unknown.</summary>
    public double? Straightness { get; private set; }

    public void ForgetHistory() => history.Clear();

    public void Record(FlightReading plane, double nowSeconds, GuideSettings settings)
    {
        var isTimeForAnotherPosition = history.Count == 0 || nowSeconds - history.Last().Seconds >= settings.HistoryStepSeconds;
        if (!isTimeForAnotherPosition)
        {
            return;
        }

        history.Enqueue((nowSeconds, plane.Position));
        while (nowSeconds - history.Peek().Seconds > settings.CourseWindowSeconds)
        {
            history.Dequeue();
        }

        Update(plane, settings);
    }

    private void Update(FlightReading plane, GuideSettings settings)
    {
        if (!plane.IsMoving(settings))
        {
            (Course, Straightness) = (null, null);
            Name = plane.OnGround ? "on the ground" : "maneuvering";
            return;
        }

        if (history.Count < FewestPositionsForACourse)
        {
            (Course, Name, Straightness) = (plane.TrackDegrees, EarthMath.Compass(plane.TrackDegrees), null);
            return;
        }

        var start = history.Peek().Position;
        var points = history.Select(entry => entry.Position).Append(plane.Position).ToList();
        var pathNm = points.Zip(points.Skip(1)).Sum(leg => EarthMath.DistanceNm(leg.First, leg.Second));
        var directNm = EarthMath.DistanceNm(start, plane.Position);
        Straightness = pathNm > ShortestPathNm ? Math.Round(directNm / pathNm, 2) : null;

        if (Straightness is null || Straightness < StraightnessBelowWhichYouAreManeuvering)
        {
            (Course, Name) = (null, "maneuvering");
            return;
        }

        Course = EarthMath.Bearing(start, plane.Position);
        Name = EarthMath.Compass(Course.Value);
    }
}
