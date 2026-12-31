using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Web.Pages;

/// <summary>A heading of the list, with the places under it.</summary>
public sealed record PlaceGroup(string Title, IReadOnlyList<ShownPlace> Places);

/// <summary>A place in the list. Where says how far it is ("2.1 nm, 1 min").</summary>
public sealed record ShownPlace(MapMarker Marker, string Where, string About, bool FitsTour = false, string? AtlasObscuraLink = null)
{
    /// <summary>The map knows the place by the same key (flight-map.js).</summary>
    public string Key => $"{Marker.List}|{Marker.Name}";
}

/// <summary>Everything the list on the Flight page and on the toolbar panel shows: the guide book, your picks, the recommendations and what is along your route.</summary>
internal static class PlaceGroups
{
    private const string YourPicks = "your_picks";
    private const string Recommendations = "recommendations";
    private const string AlongRoute = "along_route";

    /// <summary>Only the groups with places in them.</summary>
    public static IReadOnlyList<PlaceGroup> Of(GuideBook guideBook, FlightMap map, ListWording? wording = null)
    {
        wording ??= ListWording.FlightPage;
        var markers = map.Places.GroupBy(marker => (marker.List, marker.Name)).ToDictionary(same => same.Key, same => same.First());

        MapMarker MarkerOf(string list, ListedPlace place) =>
            markers.GetValueOrDefault((list, place.Name)) ?? new MapMarker(place.Name, place.Type ?? "", list, null, false, 0, 0);

        PlaceGroup Listed(string title, string list, IReadOnlyList<ListedPlace>? places, Func<ListedPlace, string> where) =>
            new(title, [.. (places ?? []).Select(place =>
                new ShownPlace(MarkerOf(list, place), where(place), place.About ?? PlaceKindName.Of(place.Type), place.FitsTour == true))]);

        List<PlaceGroup> groups =
        [
            new("Your picks", [.. map.Picks.Select(pick => PickOf(pick, map, wording))]),
            Listed(wording.AheadTitle, "ahead_now", guideBook.AheadNow, place => WayThere.Join(wording, WayThere.Miles(place.DistNm), Minutes(place.EtaMin))),
            Listed("On your course", "ahead_course", guideBook.AheadCourse, place => DistanceAndClock(place, wording)),
            Listed("Around you", "around", guideBook.Around, place => DistanceAndClock(place, wording)),
            Listed("Passed", "passed", guideBook.Passed, place => place.MinAgo is { } minutes ? $"{minutes} min ago" : ""),
            new("Recommendations", [.. map.Recommendations.Select(sight => SightOf(sight, Recommendations, map, wording))]),
            new("Along GPS route", [.. map.AlongRoute.Select(sight => SightOf(sight, AlongRoute, map, wording))]),
        ];
        return [.. groups.Where(group => group.Places.Count > 0)];
    }

    /// <summary>A place you clicked on the map that is in none of the lists.</summary>
    public static ShownPlace OnTheMap(MapMarker marker, FlightMap map) =>
        new(marker, WayThere.Text(map, marker.Lat, marker.Lon), marker.Description ?? PlaceKindName.Of(marker.Type));

    private static ShownPlace PickOf(MapPick pick, FlightMap map, ListWording wording) => new(
        new MapMarker(pick.Name, pick.Type, YourPicks, pick.Filter, pick.Wikipedia, pick.Lat, pick.Lon, pick.Id, pick.About, WikipediaLink: pick.WikipediaLink),
        WayThere.Text(map, pick.Lat, pick.Lon, wording),
        pick.About ?? PlaceKindName.Of(pick.Type));

    /// <summary>The marker on the map knows more than the sight, such as whether there is an article.</summary>
    private static ShownPlace SightOf(FarSight sight, string list, FlightMap map, ListWording wording) => new(
        map.Places.FirstOrDefault(marker => marker.List == list && marker.Name == sight.Name)
            ?? new MapMarker(sight.Name, sight.Type, list, sight.Filter, false, sight.Lat, sight.Lon, sight.Id, sight.About, WikipediaLink: sight.WikipediaLink),
        WayThere.Text(map, sight.Lat, sight.Lon, wording),
        sight.About ?? PlaceKindName.Of(sight.Type),
        sight.Tour,
        sight.AtlasObscuraLink);

    private static string DistanceAndClock(ListedPlace place, ListWording wording) =>
        WayThere.Join(wording, WayThere.Miles(place.DistNm), place.Clock is { } clock ? $"{clock} o'clock" : "");

    /// <summary>Whole minutes, and never 0.</summary>
    private static string Minutes(double? minutes) =>
        minutes is { } exact ? $"{Math.Max(1, Math.Round(exact, MidpointRounding.AwayFromZero))} min" : "";
}
