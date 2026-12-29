using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Guide;

/// <summary>The closest town and the closest airport.</summary>
internal static class NearestTownAndAirport
{
    /// <summary>The closest known place of these types: name, type, distance, clock position (and ICAO code).</summary>
    public static NearestPlace? Of(FlightReading plane, IEnumerable<Place> places, IReadOnlyList<string> types)
    {
        var closest = places
            .Where(place => types.Contains(place.Type))
            .Select(place => (Place: place, Seen: plane.SeeClosest(place.Points)))
            .OrderBy(entry => entry.Seen.DistanceNm)
            .FirstOrDefault();
        return closest.Place is null
            ? null
            : new NearestPlace(
                closest.Place.Name, closest.Place.Type.Split(' ')[^1], Math.Round(closest.Seen.DistanceNm, 1), closest.Seen.Clock, closest.Seen.Side,
                closest.Place.Code);
    }
}
