using System.Globalization;
using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Core.Domain.Places;

/// <summary>
/// The first sentence when the guide speaks up, which FlightGuide says itself: an AI forgets where it was, or gets it wrong.
/// "On your left, about 2 miles away: De Haar Castle." Or "About 95 miles away to the southwest: Mountain fire."
/// </summary>
public static class StoryOpening
{
    private const double CloseNm = 10;
    private const double RoundToNm = 5;
    private const double DegreesBetweenNames = 45;

    private static readonly string[] Directions = ["north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest"];

    /// <summary>A place you can see. The name stands on its own, as with a region.</summary>
    public static string OfASight(string side, double distanceNm, string name)
    {
        var where = side switch
        {
            Sides.RightBelow => "Right below us",
            Sides.Ahead => $"Ahead, {Away(distanceNm)}",
            Sides.AheadLeft => $"Ahead on your left, {Away(distanceNm)}",
            Sides.AheadRight => $"Ahead on your right, {Away(distanceNm)}",
            Sides.Left or Sides.BehindLeft => $"On your left, {Away(distanceNm)}",
            _ => $"On your right, {Away(distanceNm)}",
        };
        return $"{where}: {name}.";
    }

    private static string Away(double distanceNm) => Math.Round(distanceNm) switch
    {
        0 => "less than a mile away",
        1 => "about a mile away",
        var miles => string.Create(CultureInfo.InvariantCulture, $"about {miles} miles away"),
    };

    /// <summary>Something that happened, or a place with a past. Only facts, because "Here's a story" is tiring to hear every time.</summary>
    /// <param name="turn">Counts up with every story about the past: the sentences take turns.</param>
    public static string OfThePast(string name, LatLon here, LatLon there, int turn)
    {
        var distanceNm = EarthMath.DistanceNm(here, there);
        var away = Away(distanceNm < CloseNm ? distanceNm : Math.Round(distanceNm / RoundToNm) * RoundToNm);
        var direction = DirectionTo(here, there);
        string[] inTurn = [$"{char.ToUpperInvariant(away[0])}{away[1..]} to the {direction}: {name}.", $"{name}, {away} to the {direction}.", $"To the {direction}, {away}: {name}."];
        return inTurn[turn % inTurn.Length];
    }

    /// <summary>One of the eight names that the guide says, such as "southwest".</summary>
    public static string DirectionTo(LatLon here, LatLon there) =>
        Directions[(int)Math.Round(EarthMath.Bearing(here, there) / DegreesBetweenNames) % Directions.Length];

    /// <summary>The name stands on its own, because it can be anything: Sahara, Andes, Province of Cosenza.</summary>
    /// <param name="turn">Counts up with every story about a region: the sentences take turns.</param>
    public static string OfARegion(string name, int turn)
    {
        string[] inTurn = [$"Below us: {name}.", $"All around us: {name}.", $"Where we are now: {name}.", $"The area we're flying over: {name}."];
        return inTurn[turn % inTurn.Length];
    }

    /// <summary>For a region you already heard about on this flight.</summary>
    public static string OfTheSameRegion(string name, int turn)
    {
        string[] inTurn = [$"Still below us: {name}.", $"More about this area: {name}.", $"Still around us: {name}."];
        return inTurn[turn % inTurn.Length];
    }
}
