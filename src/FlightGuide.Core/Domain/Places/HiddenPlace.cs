using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Core.Domain.Places;

/// <summary>A place you hid, and where it is. Without a spot the name is hidden everywhere: older settings files only have the name.</summary>
public sealed record HiddenPlace(string Name, double? Lat = null, double? Lon = null);

/// <summary>The places the guide book leaves out. A name alone does not say which place it is: there are many churches called St Mary's.</summary>
public sealed class PlacesLeftOut(IEnumerable<HiddenPlace> places)
{
    private readonly ILookup<string, HiddenPlace> bySimpleName = places.ToLookup(place => PlaceNames.Simplify(place.Name));

    public bool Contains(Place place) => bySimpleName[PlaceNames.Simplify(place.Name)].Any(hidden => IsSamePlace(hidden, place.Points));

    public bool Contains(MapMarker marker) =>
        bySimpleName[PlaceNames.Simplify(marker.Name)].Any(hidden => IsSamePlace(hidden, [new LatLon(marker.Lat, marker.Lon)]));

    private static bool IsSamePlace(HiddenPlace hidden, IReadOnlyList<LatLon> points) =>
        hidden is not { Lat: { } latitude, Lon: { } longitude } || Namesakes.AreSamePlace(new LatLon(latitude, longitude), points);
}
