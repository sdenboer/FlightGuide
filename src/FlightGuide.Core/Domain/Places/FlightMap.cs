using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Core.Domain.Places;

/// <summary>
/// What the page's map draws, from the same lists as the guide book (so the map and the list always agree). It is for the page only:
/// it is not part of the guide book, and Claude Desktop never gets it. Without a flight, Lat and Lon are left out and there are no places.
/// </summary>
public sealed record FlightMap
{
    public double? Lat { get; init; }

    public double? Lon { get; init; }

    public int? Heading { get; init; }

    /// <summary>The sim's magnetic variation (east positive), so the page can show magnetic headings to fly; null when unknown.</summary>
    public double? MagVar { get; init; }

    /// <summary>Ground speed, for the minutes to a place on the page.</summary>
    public int? SpeedKt { get; init; }

    public int? Track { get; init; }

    /// <summary>The direction of the course (the line you have been flying), when there is one.</summary>
    public int? Course { get; init; }

    public MapRanges? Ranges { get; init; }

    /// <summary>The points of the flight plan in the plane's GPS, in order. Empty until the toolbar panel has read it.</summary>
    public IReadOnlyList<LatLon> FlightPlan { get; init; } = [];

    public IReadOnlyList<MapMarker> Places { get; init; } = [];

    /// <summary>
    /// Very famous places in view in every direction, off your route: the list "Recommendations" of the guide book. Their markers are in
    /// <see cref="Places"/> too, with list recommendations.
    /// </summary>
    public IReadOnlyList<FarSight> Recommendations { get; init; } = [];

    /// <summary>The best places close to the flight plan that are still ahead, in the order you pass them. Their markers are in <see cref="Places"/> too.</summary>
    public IReadOnlyList<FarSight> AlongRoute { get; init; } = [];

    /// <summary>Your picks: the places you added to the guide book from the map, with where they are from you now (list your_picks in <see cref="Places"/>).</summary>
    public IReadOnlyList<MapPick> Picks { get; init; } = [];

    public static FlightMap Empty { get; } = new();
}

/// <summary>The names of the lists a marker can be in, as the page knows them.</summary>
internal static class MarkerLists
{
    public const string AheadNow = "ahead_now";
    public const string AheadCourse = "ahead_course";
    public const string Around = "around";
    public const string Passed = "passed";
    public const string Recommendations = "recommendations";
    public const string AlongRoute = "along_route";
    public const string YourPicks = "your_picks";
    public const string Explore = "explore";
    public const string Told = "told";
}

/// <summary>The distances of the shapes the map can show: the look-ahead cone, the course line and the circle around you.</summary>
public sealed record MapRanges(double AroundNm, double TrackAheadNm, double TrackWidthNm, double CourseAheadNm, double CourseWidthNm);

/// <summary>
/// One place of the guide book, where it is closest to you. List is one of <see cref="MarkerLists"/>. Filter is the place's
/// filter id (it names its icon); Wikipedia is true for a place with an article. Wikidata is the number of that article, for a place to explore,
/// and WikipediaLink its page, when it is known.
/// </summary>
public sealed record MapMarker(
    string Name, string Type, string List, string? Filter, bool Wikipedia, double Lat, double Lon, string? Id = null,
    string? Description = null, int? Year = null, string? Wikidata = null, string? WikipediaLink = null);

/// <summary>
/// One of your picks on the page: what it is, how far and in which direction it is now, and its id to take it off again.
/// About is the one line about it, when it has one.
/// </summary>
public sealed record MapPick(
    string Id, string Name, string Type, string? Filter, bool Wikipedia, double DistNm, int Clock, string Compass, double Lat, double Lon,
    string? About = null, string? WikipediaLink = null);

/// <summary>
/// A place you picked on the map (the star on its card): it stays in "Your picks" until you take it off again, over every flight.
/// Id is the place's own id (map or Wikipedia); the rest is what it was when you picked it.
/// About is the one line about it and WikipediaLink its article, kept because the lookups do not find every pick far from your route.
/// </summary>
public sealed record PickedPlace(
    string Id, string Name, string Type, string? Filter, double Lat, double Lon, bool Wikipedia, string? About = null, string? WikipediaLink = null);

/// <summary>
/// A very famous place in view, off your route: how far, in which direction (compass and clock), and
/// whether it is one of your tour's places (a castle on a history tour) rather than a famous place of any kind. About is the one
/// line about it, when it has one.
/// </summary>
public sealed record FarSight(
    string Name, string Type, string? Filter, double DistNm, int Clock, string Compass, double Lat, double Lon, bool Tour = false, string? Id = null,
    string? AtlasObscuraLink = null, string? About = null, string? WikipediaLink = null);
