namespace FlightGuide.Core.Domain.Geography;

/// <summary>
/// The side of the plane a place is on, in the words the guide says: eight equal parts of the circle around the nose. The app works
/// this out, because an AI makes mistakes when it turns a clock position into a side.
/// </summary>
internal static class Sides
{
    public const string Ahead = "ahead";
    public const string AheadRight = "ahead on the right";
    public const string Right = "right";
    public const string BehindRight = "behind on the right";
    public const string Behind = "behind";
    public const string BehindLeft = "behind on the left";
    public const string Left = "left";
    public const string AheadLeft = "ahead on the left";
    public const string RightBelow = "right below";

    /// <summary>Clockwise from the nose.</summary>
    private static readonly string[] Clockwise = [Ahead, AheadRight, Right, BehindRight, Behind, BehindLeft, Left, AheadLeft];

    /// <param name="relativeDegrees">The direction relative to the nose, clockwise.</param>
    public static string Of(double relativeDegrees)
    {
        var degreesPerSide = 360.0 / Clockwise.Length;
        return Clockwise[(int)Math.Round(EarthMath.Modulo(relativeDegrees, 360) / degreesPerSide) % Clockwise.Length];
    }
}
