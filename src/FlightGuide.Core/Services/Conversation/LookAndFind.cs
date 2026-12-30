using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Guide;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>The guide's look and find tools. They search the whole map and Wikipedia, with every filter.</summary>
public sealed class LookAndFind(IPlaceStore placeStore, ISettingsStore settingsStore) : ILookAndFind
{
    private const double UnknownDistanceNm = 1;
    private const int DegreesPerHour = 30;

    /// <summary>The map filters a misspelled name is looked for in: the places people name.</summary>
    private static readonly HashSet<string> CloseSpellingMapFilters = [NearbyTowns.TownsFilter, "villages", "hamlets"];

    public PlaceAnswer Look(GuideBook guideBook, int? clock, double? distanceNm)
    {
        var plane = PlaneOf(guideBook);
        var settings = settingsStore.Current;
        var isBelow = clock is null || distanceNm == 0;
        var spot = plane.Position;
        var radiusNm = settings.LookNm;
        if (!isBelow)
        {
            var distance = distanceNm ?? UnknownDistanceNm;
            spot = EarthMath.Project(plane.Position, plane.HeadingDegrees + clock!.Value * DegreesPerHour, distance);
            radiusNm = Math.Max(settings.LookNm, distance * settings.LookShareOfDistance);
        }

        // A city is one point at its centre on the map, so it is also found when the spot is over its built-up area.
        var found = new List<(double Rank, double Tie, ToolPlace Item)>();
        foreach (var place in PlacesNear(spot, radiusNm + NearbyTowns.CityReachNm, null))
        {
            var offNm = Math.Max(0, EarthMath.DistanceToShape(spot, place.Points) - NearbyTowns.ReachNm(place.Type));
            if (offNm <= radiusNm)
            {
                found.Add((offNm, 0, Describe(plane, place)));
            }
        }

        return Answer(found, settings.LookResults, $"Nothing with a name within {GuideBookNumbers.OneDecimal(radiusNm)} nm of that spot.");
    }

    /// <summary>Best matches first (the exact name, then names that start with it, then the rest), closest first.</summary>
    public PlaceAnswer Find(GuideBook guideBook, string name)
    {
        var plane = PlaneOf(guideBook);
        var settings = settingsStore.Current;
        var wanted = PlaceNames.Simplify(name);
        var found = new List<(double Rank, double Tie, ToolPlace Item)>();
        foreach (var place in PlacesNear(plane.Position, settings.FindNm, name))
        {
            var item = Describe(plane, place);
            if (item.DistNm <= settings.FindNm)
            {
                var key = PlaceNames.Simplify(item.Name);
                var match = key == wanted ? 0 : key.StartsWith(wanted, StringComparison.Ordinal) ? 1 : 2;
                found.Add((match, item.DistNm, item));
            }
        }

        if (found.Count == 0)
        {
            found = SpelledClose(plane, wanted, settings.FindNm);
        }

        return Answer(found, settings.FindResults, $"Nothing called \"{name}\" within {settings.FindNm} nm.");
    }

    /// <summary>
    /// When no name contains what was asked: the towns, villages and articles whose name is spelled close to it, best first.
    /// Speech recognition often gets a local name a little wrong ("Aepoldorn" for Apeldoorn). Marked close_spelling.
    /// </summary>
    private List<(double Rank, double Tie, ToolPlace Item)> SpelledClose(FlightReading plane, string wanted, double radiusNm)
    {
        var found = new List<(double Rank, double Tie, ToolPlace Item)>();
        var box = EarthMath.BoxAround([plane.Position], radiusNm);
        var places = placeStore.MapPlacesIn(box, CloseSpellingMapFilters).ToList();
        places.AddRange(placeStore.WikipediaPlacesIn(box, null));
        foreach (var place in places)
        {
            if (CloseSpelling.Mistakes(wanted, PlaceNames.Simplify(place.Name)) is not { } mistakes)
            {
                continue;
            }

            var item = Describe(plane, place) with { CloseSpelling = true };
            if (item.DistNm <= radiusNm)
            {
                found.Add((mistakes, item.DistNm, item));
            }
        }

        return found;
    }

    /// <summary>The plane as the guide book tells it. Throws when the guide book has no flight.</summary>
    private static FlightReading PlaneOf(GuideBook guideBook)
    {
        if (!guideBook.IsOk())
        {
            throw new InvalidOperationException($"FlightGuide doesn't know where we are: {guideBook.Status}");
        }

        return new FlightReading(guideBook.Lat!.Value, guideBook.Lon!.Value, 0, 0, guideBook.Heading!.Value, 0, 0, false);
    }

    /// <summary>Map places and Wikipedia articles in a box around a point, with every filter.</summary>
    private List<Place> PlacesNear(LatLon spot, double radiusNm, string? nameContains)
    {
        var box = EarthMath.BoxAround([spot], radiusNm);
        var places = placeStore.MapPlacesIn(box, null, nameContains).ToList();
        places.AddRange(placeStore.WikipediaPlacesIn(box, null, nameContains));
        return places;
    }

    /// <summary>What the guide needs: name, type, how far and at what clock position, seen from the plane.</summary>
    private static ToolPlace Describe(FlightReading plane, Place place)
    {
        var seen = plane.SeeClosest(place.Points);
        return new ToolPlace(
            place.Name, place.Type, Math.Round(seen.DistanceNm, 1), seen.Clock, seen.Side,
            seen.IsRightBelow ? true : null, place.HasWikipediaArticle ? true : null);
    }

    /// <summary>The closest ones, each name once (on a tie the map feature wins over its article).</summary>
    private static PlaceAnswer Answer(List<(double Rank, double Tie, ToolPlace Item)> found, int howMany, string nothingFound)
    {
        var ordered = found
            .OrderBy(entry => entry.Rank).ThenBy(entry => entry.Tie)
            .ThenBy(entry => entry.Item.Type.StartsWith("Wikipedia", StringComparison.Ordinal))
            .Select(entry => entry.Item)
            .DistinctBy(item => PlaceNames.Simplify(item.Name))
            .Take(howMany)
            .ToList();
        return ordered.Count > 0 ? new PlaceAnswer(ordered, null) : new PlaceAnswer([], nothingFound);
    }
}
