using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>
/// Which places are at the right distance to speak up about: near enough to see, not hidden under the plane, and not behind you before the
/// story ends. A fast plane needs time and a high plane looks far, so both count: a bush plane at 10,000 ft reaches farther than one at 800 ft.
/// </summary>
/// <param name="FlyingSeconds">What you reach within this time.</param>
/// <param name="TimesHeight">Or this many times your height above the ground, when that is more.</param>
/// <param name="LeastNm">Low and slow there must be something to tell about too.</param>
internal sealed record StoryReach(double FlyingSeconds, double TimesHeight, double LeastNm)
{
    /// <summary>To the left and right of the track; what is farther back you have passed.</summary>
    private const double SideDegrees = 100;

    private const double MostNm = 15;

    /// <summary>Farther than this many times your height you look almost flat over the ground, however fast you fly.</summary>
    private const double FlatViewTimesHeight = 25;

    // The nose hides more of the ground than the side window does.
    private const double NoseDegrees = 45;
    private const double HiddenByTheNoseTimesHeight = 3.5;
    private const double HiddenBesideYouTimesHeight = 1.5;

    /// <summary>The answer of the AI and an ordinary story.</summary>
    private const double StorySeconds = 28;

    private const double SecondsPerHour = 3600;

    private static readonly StoryReach Close = new(FlyingSeconds: 45, TimesHeight: 3, LeastNm: 1);
    private static readonly StoryReach Normal = new(FlyingSeconds: 90, TimesHeight: 4, LeastNm: 1.5);
    private static readonly StoryReach Far = new(FlyingSeconds: 135, TimesHeight: 5, LeastNm: 2);

    public static StoryReach Of(StoryDistance distance) => distance switch
    {
        StoryDistance.Close => Close,
        StoryDistance.Far => Far,
        _ => Normal,
    };

    public double FarthestNm(FlightReading plane)
    {
        var heightNm = HeightNm(plane);
        var flyingNm = Math.Min(NmIn(FlyingSeconds, plane), heightNm * FlatViewTimesHeight);
        return Math.Clamp(Math.Max(flyingNm, heightNm * TimesHeight), LeastNm, MostNm);
    }

    public static bool IsPassed(Sighting seen) => seen.DistanceNm > 0 && !seen.IsAlongTheTrack(SideDegrees);

    /// <summary>Can you see this spot now, and is it still not behind you when the story ends?</summary>
    public static bool StaysInView(FlightReading plane, LatLon spot)
    {
        var seen = plane.See(spot);
        var hiddenTimesHeight = seen.IsAlongTheTrack(NoseDegrees) ? HiddenByTheNoseTimesHeight : HiddenBesideYouTimesHeight;
        if (seen.DistanceNm < HeightNm(plane) * hiddenTimesHeight)
        {
            return false;
        }

        return plane.After(StorySeconds).See(spot).IsAlongTheTrack(SideDegrees);
    }

    private static double NmIn(double seconds, FlightReading plane) => plane.SpeedKnots * seconds / SecondsPerHour;

    private static double HeightNm(FlightReading plane) => plane.HeightAboveGroundFeet / EarthMath.FeetPerNm;
}
