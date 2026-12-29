using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>What FlightGuide works out when you ask the guide "what's next?" or "plan a tour". Fixed rules; the guide only says the answer.</summary>
internal static class OnRequest
{
    /// <summary>Next is ahead: within this angle of the track.</summary>
    private const double AheadDegrees = 45;

    private const int StopsInAPlan = 5;

    /// <summary>
    /// The place with the highest score ahead, as far as the Recommendations go, that the guide has not told about; null when there is
    /// none. Ordinary towns stay out, except world cities.
    /// </summary>
    public static ListedPlace? Next(FlightReading plane, IEnumerable<Place> famous, FameFilter fame, ToldPlaces told, PlacesLeftOut hidden, GuideSettings settings)
    {
        var next = fame.BestFirst(famous.Where(fame.IsWorthVisiting))
            .Where(place => !told.Contains(place.Name, place.Wikidata) && !hidden.Contains(place))
            .Select(place => (Place: place, Sighting: plane.See(place.Points[0])))
            .FirstOrDefault(next => next.Sighting.DistanceNm <= Recommendations.RadiusNm(settings) && next.Sighting.IsAlongTheTrack(AheadDegrees));
        if (next.Place is null)
        {
            return null;
        }

        var listed = Listed(next.Place, next.Sighting, fame);
        return plane.IsMoving(settings) ? listed with { EtaMin = Math.Round(next.Sighting.MinutesToGetThere) } : listed;
    }

    /// <summary>Up to five stops: the highest scores of the Recommendations you have not heard about, each time flying to the nearest one left.</summary>
    public static TourPlan Plan(FlightReading plane, IEnumerable<Place> recommended, FameFilter fame, ToldPlaces told)
    {
        var left = fame.BestFirst(recommended).Where(place => !told.Contains(place.Name, place.Wikidata)).Take(StopsInAPlan).ToList();
        var stops = new List<ListedPlace>();
        var picks = new List<PickedPlace>();
        var here = plane.Position;
        while (left.Count > 0)
        {
            var nearest = left.MinBy(place => EarthMath.DistanceNm(here, place.Points[0]))!;
            var legNm = EarthMath.DistanceNm(here, nearest.Points[0]);
            left.Remove(nearest);
            here = nearest.Points[0];
            stops.Add(Listed(nearest, plane.See(here), fame) with { LegNm = Math.Round(legNm) });
            var spot = here.Rounded();
            picks.Add(new PickedPlace(
                nearest.Id, nearest.Name, nearest.Type, nearest.Filter, spot.Latitude, spot.Longitude, Wikipedia: true, nearest.Description, nearest.WikipediaLink));
        }

        return new TourPlan(stops, picks);
    }

    private static ListedPlace Listed(Place place, Sighting sighting, FameFilter fame) => fame.Describe(place, new ListedPlace
    {
        Name = place.Name,
        Type = place.Type,
        DistNm = Math.Round(sighting.DistanceNm),
        Clock = sighting.Clock,
        Side = sighting.Side,
        Compass = sighting.Compass,
        HdgToFly = sighting.HeadingToFly,
    });
}
