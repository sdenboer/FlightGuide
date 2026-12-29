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
        var isMoving = plane.IsMoving(settings);
        var places = around.Places.Concat(around.Famous).ToList();
        if (places.FirstOrDefault(place => place.Id == marker.Id) is { } found)
        {
            var article = ArticleOf(found, places, fame);
            var hasArticle = found.HasWikipediaArticle || article is not null;
            return fame.Describe(article, YourPicks.ForNotes(found.Name, found.Type, hasArticle, plane.SeeClosest(found.Points), isMoving));
        }

        var seen = plane.See(new LatLon(marker.Lat, marker.Lon));
        return YourPicks.ForNotes(marker.Name, marker.Type, marker.Wikipedia, seen, isMoving) with { Wikidata = marker.Wikidata, About = marker.Description };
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
