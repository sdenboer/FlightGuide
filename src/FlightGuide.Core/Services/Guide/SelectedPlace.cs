using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>The place the pilot selected on the page, as it is seen from the plane now.</summary>
internal static class SelectedPlace
{
    /// <summary>By its id, because names are not unique. A place the lookups do not know (one far from your route) is what its marker says.</summary>
    public static ListedPlace See(FlightReading plane, MapMarker marker, Surroundings around, GuideSettings settings, FameFilter fame)
    {
        var seen = FromItsSpot(plane, marker, around, settings, fame);
        var isBelow = around.Below.Values.Any(below => below.Id == marker.Id) || around.IsBelow(seen.Name, seen.Wikidata);
        return isBelow ? seen with { DistNm = 0, Side = Sides.RightBelow, Clock = null, Compass = null, HdgToFly = null, EtaMin = null } : seen;
    }

    private static ListedPlace FromItsSpot(FlightReading plane, MapMarker marker, Surroundings around, GuideSettings settings, FameFilter fame)
    {
        var isMoving = plane.IsMoving(settings);
        var places = around.Places.Concat(around.Famous).ToList();
        if (places.FirstOrDefault(place => place.Id == marker.Id) is { } found)
        {
            var article = ArticleOf(found, places, fame);
            var hasArticle = found.HasWikipediaArticle || article is not null;
            return fame.Describe(article, YourPicks.ForGuideBook(found.Name, found.Type, hasArticle, plane.SeeClosest(found.Points), isMoving));
        }

        var seen = plane.See(new LatLon(marker.Lat, marker.Lon));
        return YourPicks.ForGuideBook(marker.Name, marker.Type, marker.Wikipedia, seen, isMoving) with { Wikidata = marker.Wikidata, About = marker.Description };
    }

    private static Place? ArticleOf(Place found, List<Place> places, FameFilter fame)
    {
        if (found.Source == PlaceSource.Wikipedia)
        {
            return found;
        }

        var samePlaces = new SamePlaces(places);
        return fame.BestArticles(places, samePlaces).GetValueOrDefault(samePlaces.KeyOf(found));
    }
}
