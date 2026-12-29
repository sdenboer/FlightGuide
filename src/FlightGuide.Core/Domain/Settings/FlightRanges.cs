namespace FlightGuide.Core.Domain.Settings;

/// <summary>
/// How far and how wide the lists look. Four numbers are the choice (look ahead, around you, course length, course window);
/// the rest follows from them: the beams in front of you scale with the course length, the widths with around you.
/// Distances are nautical miles.
/// </summary>
public sealed record FlightRanges(
    double LookupAheadNm,
    double AroundNm,
    double CourseAheadNm,
    int CourseWindowSeconds,
    double TrackAheadNm,
    double TrackWidthNm,
    double CourseWidthNm,
    double PassedWidthNm,
    double ForgetNm)
{
    // The numbers of the demo flight (95 knots, 1,200 ft above the ground): the formulas give exactly these there.
    private const double AnchorKnots = 95;
    private const double AnchorFeet = 1200;
    private const double AnchorLookAheadNm = 20;
    private const double AnchorAroundNm = 2.7;
    private const double AnchorCourseAheadNm = 16;
    private const double AnchorTrackAheadNm = 3;
    private const double AnchorTrackWidthNm = 0.8;
    private const double AnchorCourseWidthNm = 1.6;
    private const double ForgetPerLookAhead = 1.5;

    public const double LeastLookAheadNm = 5;
    public const double MostLookAheadNm = 60;
    private const double LeastAroundNm = 2;
    public const double MostAroundNm = 15;

    public const int StandardCourseWindowSeconds = 5 * 60;

    /// <summary>What the page offers to go back to (Reset): a low and slow flight, 100 knots at 3,000 ft.</summary>
    public static FlightRanges LowAndSlow { get; } = ForFlight(100, 3000);

    /// <summary>Your own four numbers; the rest follows.</summary>
    public static FlightRanges Custom(double lookupAheadNm, double aroundNm, double courseAheadNm, int courseWindowSeconds) => new(
        lookupAheadNm,
        aroundNm,
        courseAheadNm,
        courseWindowSeconds,
        Rounded(courseAheadNm * AnchorTrackAheadNm / AnchorCourseAheadNm),
        Rounded(aroundNm * AnchorTrackWidthNm / AnchorAroundNm),
        Rounded(aroundNm * AnchorCourseWidthNm / AnchorAroundNm),
        Rounded(aroundNm * AnchorTrackWidthNm / AnchorAroundNm),
        Rounded(lookupAheadNm * ForgetPerLookAhead));

    /// <summary>
    /// Forward distances are minutes of flying, so they grow with your speed. Sideways distances grow with your height:
    /// the higher you are, the further to the sides you see.
    /// </summary>
    public static FlightRanges ForFlight(double speedKnots, double heightAboveGroundFeet)
    {
        var lookAhead = Math.Round(Math.Clamp(speedKnots * AnchorLookAheadNm / AnchorKnots, LeastLookAheadNm, MostLookAheadNm), 1);
        var courseAhead = Math.Round(Math.Clamp(speedKnots * AnchorCourseAheadNm / AnchorKnots, LeastLookAheadNm, MostLookAheadNm), 1);
        var around = Math.Round(Math.Clamp(heightAboveGroundFeet / AnchorFeet * AnchorAroundNm, LeastAroundNm, MostAroundNm), 1);
        return Custom(lookAhead, around, courseAhead, StandardCourseWindowSeconds);
    }

    /// <summary>
    /// The ranges to use when <paramref name="target"/> is what the flight asks for now: a number only moves when the new one is more
    /// than <paramref name="worthChanging"/> (0.1 is 10%) away, so places do not flicker in and out of the lists.
    /// </summary>
    public FlightRanges MovedTowards(FlightRanges target, double worthChanging)
    {
        double Pick(double current, double wanted) => Math.Abs(wanted - current) > current * worthChanging ? wanted : current;
        return Custom(
            Pick(LookupAheadNm, target.LookupAheadNm),
            Pick(AroundNm, target.AroundNm),
            Pick(CourseAheadNm, target.CourseAheadNm),
            CourseWindowSeconds);
    }

    private static double Rounded(double value) => Math.Round(value, 2);
}
