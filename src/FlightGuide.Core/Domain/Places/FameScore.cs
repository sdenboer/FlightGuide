using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Core.Domain.Places;

/// <summary>
/// How famous a place is: score = views × kind × town factor × boost. The views are Wikipedia page views in a year, the kind says
/// what a view is worth (a sight 1, a river 0.1), the town factor lowers a town that is only looked up because many people live
/// there, and the boost raises places in quiet regions. The numbers are in <see cref="FameRules"/>.
/// </summary>
public static class FameScore
{
    /// <summary>What to multiply all views by, so that a score keeps its meaning when Wikipedia as a whole gets more or fewer readers.</summary>
    public static double YardstickFactor(IEnumerable<double> views, YardstickRules rules)
    {
        var atRank = views.OrderDescending().Skip(rules.Rank - 1).FirstOrDefault();
        return atRank > 0
            ? rules.Views / atRank
            : throw new InvalidOperationException($"Fewer than {rules.Rank:N0} articles have page views: the list of page views cannot be right.");
    }

    /// <summary>The normal score. <paramref name="population"/> 0: not known.</summary>
    public static double Score(string kind, double views, long population, double boost, FameRules rules)
    {
        var worth = views * rules.CountsAs[kind];
        return kind == PlaceKind.Town ? worth * TownFactor(views, population, rules.Town) : worth * boost;
    }

    /// <summary>The score of a place on a tour it fits: its kind does not matter there, and a town not how many people live in it.</summary>
    public static double TourScore(string kind, double views, double boost, bool isEvent, FameRules rules) =>
        isEvent ? views * rules.EventOnItsTour
        : kind == PlaceKind.Town ? views * rules.CountsAs[PlaceKind.Town]
        : views * boost;

    private static double TownFactor(double views, long population, TownRules rules) =>
        population > 0 ? Math.Clamp(Math.Sqrt(views / population / rules.NormalViewsPerResident), rules.LeastFactor, rules.MostFactor) : 1;

    /// <summary>A town that is looked up less than towns of its size people visit.</summary>
    public static bool IsOrdinaryTown(string kind, double views, long population, TownRules rules) =>
        kind == PlaceKind.Town && population > 0 && views / population < rules.OrdinaryBelowViewsPerResident;

    /// <param name="viewsAround">The views of the place at the boost's rank around, from <see cref="ViewsAround"/>.</param>
    public static double Boost(string kind, double viewsAround, BoostRules rules) =>
        kind == PlaceKind.Town ? 1 : Math.Pow(Math.Clamp(rules.TypicalViews / viewsAround, 1, rules.Most), rules.Power);
}

/// <summary>
/// How well read the places around a spot are: the views of the 10th most viewed one within 40 nm. Spots are rounded first, so
/// neighbours share one answer. Safe to ask from several threads.
/// </summary>
public sealed class ViewsAround
{
    private const double DegreesInCircle = 360;

    private readonly BoostRules rules;
    private readonly Dictionary<(int Lat, int Lon), List<(LatLon Where, double Views)>> squares = [];
    private readonly System.Collections.Concurrent.ConcurrentDictionary<(long Lat, long Lon), double> answers = [];

    /// <param name="places">The places that count: with the boost's Wikipedia types and at least its views.</param>
    public ViewsAround(IEnumerable<(LatLon Where, double Views)> places, BoostRules rules)
    {
        this.rules = rules;
        foreach (var place in places.Where(place => place.Views >= rules.LeastViews))
        {
            var square = SquareOf(place.Where.Latitude, place.Where.Longitude);
            if (!squares.TryGetValue(square, out var inSquare))
            {
                squares[square] = inSquare = [];
            }

            inSquare.Add(place);
        }
    }

    public double At(LatLon spot)
    {
        var rounded = ((long)Math.Round(spot.Latitude / rules.RoundDegrees), (long)Math.Round(spot.Longitude / rules.RoundDegrees));
        return answers.GetOrAdd(rounded, key => Find(key.Lat * rules.RoundDegrees, key.Lon * rules.RoundDegrees));
    }

    private double Find(double latitude, double longitude)
    {
        // A flat map around the spot is exact enough within 40 nm.
        var nmPerDegreeEast = EarthMath.NauticalMilesPerDegree * Math.Max(0.01, Math.Cos(EarthMath.Radians(latitude)));
        var north = rules.WithinNm / EarthMath.NauticalMilesPerDegree;
        var east = Math.Min(DegreesInCircle / 2, rules.WithinNm / nmPerDegreeEast);
        var best = new PriorityQueue<double, double>();                // the least of the best ones is on top
        for (var lat = (int)Math.Floor(latitude - north); lat <= (int)Math.Floor(latitude + north); lat++)
        {
            for (var lon = (int)Math.Floor(longitude - east); lon <= (int)Math.Floor(longitude + east); lon++)
            {
                foreach (var (where, views) in squares.GetValueOrDefault(SquareOf(lat, lon)) ?? [])
                {
                    var up = (where.Latitude - latitude) * EarthMath.NauticalMilesPerDegree;
                    var across = EarthMath.AngleDifference(where.Longitude, longitude) * nmPerDegreeEast;
                    if (Math.Sqrt((up * up) + (across * across)) > rules.WithinNm)
                    {
                        continue;
                    }

                    best.Enqueue(views, views);
                    if (best.Count > rules.Rank)
                    {
                        best.Dequeue();
                    }
                }
            }
        }

        return best.Count == rules.Rank ? best.Peek() : rules.LeastViews;
    }

    private static (int Lat, int Lon) SquareOf(double latitude, double longitude)
    {
        var lon = (int)Math.Floor(longitude);
        return ((int)Math.Floor(latitude), ((lon % 360) + 540) % 360);
    }
}
