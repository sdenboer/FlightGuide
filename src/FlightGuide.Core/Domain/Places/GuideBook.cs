using System.Text.Json.Serialization;
using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Core.Domain.Places;

/// <summary>
/// The guide book: where you are and what is around you. Serialized as snake_case JSON, this is exactly what the page
/// and Claude Desktop's guide_book tool get. Fields that are not there are left out (null).
/// </summary>
public sealed record GuideBook
{
    /// <summary>The status while there is a flight.</summary>
    public const string OkStatus = "ok";

    public required string Status { get; init; }

    public required string Updated { get; init; }

    public double? Lat { get; init; }

    public double? Lon { get; init; }

    public double? AltFt { get; init; }

    public double? AglFt { get; init; }

    public int? SpeedKt { get; init; }

    /// <summary>Only there (true) while on the ground.</summary>
    public bool? OnGround { get; init; }

    /// <summary>Only there (true) while on the ground inside the outline of the water below: a floatplane.</summary>
    public bool? OnWater { get; init; }

    public int? Heading { get; init; }

    public int? Track { get; init; }

    public string? CourseName { get; init; }

    public string? Tour { get; init; }

    /// <summary>1.0 is straight, lower is winding. Always in the JSON, null when unknown.</summary>
    public double? Straightness { get; init; }

    /// <summary>The places the pilot picked on the map to see: always here, wherever they are, with distance, clock and compass.</summary>
    public IReadOnlyList<ListedPlace>? YourPicks { get; init; }

    public IReadOnlyList<ListedPlace>? AheadNow { get; init; }

    public IReadOnlyList<ListedPlace>? AheadCourse { get; init; }

    public IReadOnlyList<ListedPlace>? Around { get; init; }

    public IReadOnlyList<ListedPlace>? Passed { get; init; }

    /// <summary>
    /// The places most worth a detour that you can see now: the ones roughly off the nose, or the best all around
    /// when the other lists have little to say. Clock is relative to the nose, Compass the direction from the plane.
    /// </summary>
    public IReadOnlyList<ListedPlace>? Recommendations { get; init; }

    /// <summary>
    /// The cities and towns within 15 nm at any clock position, closest first, whatever tour you fly. EdgeNm is roughly how
    /// far to the edge of the built-up area: 0 means you are over it.
    /// </summary>
    public IReadOnlyList<ListedPlace>? NearbyTowns { get; init; }

    /// <summary>The Famous ordinary towns within 40 nm in every direction, closest first. For the guide only: the page does not show them.</summary>
    public IReadOnlyList<ListedPlace>? Cities { get; init; }

    public IReadOnlyList<SkylinePeak>? Skyline { get; init; }

    public string? Country { get; init; }

    public string? Region { get; init; }

    public string? CrossedInto { get; init; }

    public NearestPlace? NearestTown { get; init; }

    public NearestPlace? Airport { get; init; }

    /// <summary>What is right under you: road, railway, water and area, by name. Only what is there.</summary>
    public IReadOnlyDictionary<string, string>? Below { get; init; }

    /// <summary>What is right under you that has a Wikipedia article, for the guide's texts. Not in the JSON: it is in <see cref="Below"/>.</summary>
    [JsonIgnore]
    public IReadOnlyList<ListedPlace>? PlacesBelow { get; init; }

    public string? LookupProblem { get; init; }

    public string? More { get; init; }

    /// <summary>The guide book while there is no flight: the sim is not running, or FlightGuide is starting.</summary>
    public static GuideBook WithoutFlight(string status, string updated) => new() { Status = status, Updated = updated };

    public bool IsOk() => Status == OkStatus;

    /// <summary>Only the flight itself: where we are, how high, which way and the tour. For when the guide must talk about one place and no other.</summary>
    public GuideBook WithoutPlaces() => this with
    {
        YourPicks = null,
        AheadNow = null,
        AheadCourse = null,
        Around = null,
        Passed = null,
        Recommendations = null,
        NearbyTowns = null,
        Cities = null,
        Skyline = null,
        NearestTown = null,
        Airport = null,
        Below = null,
        PlacesBelow = null,
        More = null,
    };

    /// <summary>Every place that is named anywhere in the guide book; those with the most details first.</summary>
    public IEnumerable<ListedPlace> EveryPlace() =>
    [
        .. new[] { YourPicks, AheadNow, AheadCourse, Around, Passed, Recommendations, Cities, NearbyTowns }.SelectMany(list => list ?? []),
        .. (Skyline ?? []).Select(peak => new ListedPlace { Name = peak.Name, Type = "natural peak", DistNm = peak.DistNm, Clock = peak.Clock, Side = peak.Side }),
        .. new[] { NearestTown, Airport }.OfType<NearestPlace>().Select(place => new ListedPlace { Name = place.Name, Type = place.Type, DistNm = place.DistNm, Clock = place.Clock, Side = place.Side }),
        .. (Below ?? new Dictionary<string, string>()).Select(place => new ListedPlace { Name = place.Value, Type = place.Key }),
    ];
}

/// <summary>One place in a list of the guide book. Which of the fields are there depends on the list.</summary>
public sealed record ListedPlace
{
    public required string Name { get; init; }

    public string? Type { get; init; }

    public bool? Wikipedia { get; init; }

    public double? DistNm { get; init; }

    /// <summary>For a city or town: roughly how far to the edge of its built-up area (0: you are over it).</summary>
    public double? EdgeNm { get; init; }

    public int? Clock { get; init; }

    /// <summary>The same direction in words, "ahead on the left": see <see cref="Sides"/>.</summary>
    public string? Side { get; init; }

    public double? EtaMin { get; init; }

    public string? OffTrack { get; init; }

    public string? OffCourse { get; init; }

    public int? MinAgo { get; init; }

    /// <summary>The direction from the plane ("southwest"), for the places in view and your picks.</summary>
    public string? Compass { get; init; }

    /// <summary>The heading to fly to get there: magnetic, three digits ("318°"), or true marked T ("320°T") when the sim gives no variation.</summary>
    public string? HdgToFly { get; init; }

    /// <summary>Only in a planned tour: the distance from the stop before it (or from the plane, for the first).</summary>
    public double? LegNm { get; init; }

    /// <summary>Wikidata's one line about the place, "castle in Utrecht, Netherlands".</summary>
    public string? About { get; init; }

    /// <summary>The year an event happened.</summary>
    public int? Year { get; init; }

    /// <summary>"famous", "national" or "local", by its normal score; nothing when it is less known.</summary>
    public string? Fame { get; init; }

    /// <summary>Only there (true) when the place belongs to the tour.</summary>
    public bool? FitsTour { get; init; }

    /// <summary>The place's Wikidata number, for the list of places the guide has told about. Not in the JSON.</summary>
    [JsonIgnore]
    public string? Wikidata { get; init; }

    /// <summary>Every shape of the place on the map and its article's spot, to see where it is a moment later. Not in the JSON.</summary>
    [JsonIgnore]
    public IReadOnlyList<IReadOnlyList<LatLon>> Shapes { get; init; } = [];

    /// <summary>The place on the map, for what the toolbar panel shows while the guide speaks up about it. Not in the JSON.</summary>
    [JsonIgnore]
    public MapMarker? Marker { get; init; }
}

/// <summary>A peak you can see ahead.</summary>
public sealed record SkylinePeak(string Name, int ElevFt, int DistNm, int Clock, string Side, bool? Wikipedia);

/// <summary>The closest town or airport.</summary>
public sealed record NearestPlace(string Name, string Type, double DistNm, int Clock, string Side, string? Code);
