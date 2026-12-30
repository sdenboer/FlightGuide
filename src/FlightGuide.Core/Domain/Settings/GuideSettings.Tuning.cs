using System.Text.Json.Serialization;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Domain.Settings;

/// <summary>What only tuning.json changes: how the app works inside. Not on the page.</summary>
public sealed partial record GuideSettings
{
    // Track history and general course
    public int HistoryStepSeconds { get; init; } = 10;

    /// <summary>Slower than this there is no course and no ETA, and the lists look all around you.</summary>
    public int MinSpeedKnots { get; init; } = 30;

    // How often each lookup runs, in whole seconds
    public LookupSeconds LookupEverySeconds { get; init; } = new();

    /// <summary>On the ground (or slower than the minimum speed) the lists look this far all around instead.</summary>
    public double GroundAroundNm { get; init; } = 5.0;

    public double AirportNm { get; init; } = 3.0;

    /// <summary>Closer than this ahead counts as around.</summary>
    public double AheadMinNm { get; init; } = 0.3;

    public int PassedWindowSeconds { get; init; } = 10 * 60;

    // Distant peaks
    public double SkylineNm { get; init; } = 40;

    public double SkylineHalfAngleDegrees { get; init; } = 40;

    /// <summary>A peak must be this much higher than the ground below you.</summary>
    public double SkylineMinRiseMetres { get; init; } = 150;

    public int SkylineShow { get; init; } = 5;

    /// <summary>After crossing into another province or state, mention it this long.</summary>
    public int CrossedShowSeconds { get; init; } = 5 * 60;

    /// <summary>What counts for the nearest town.</summary>
    public IReadOnlyList<string> TownTypes { get; init; } = ["place city", "place town", "place village"];

    /// <summary>What counts for the airport.</summary>
    public IReadOnlyList<string> AirportTypes { get; init; } = ["aeroway aerodrome", "aeroway airstrip"];

    // What is right below you
    public double BelowNm { get; init; } = 0.3;

    /// <summary>A neighbourhood, village or town: the closest one within this distance.</summary>
    public double BelowAreaNm { get; init; } = 1.0;

    /// <summary>OpenStreetMap type (or its first word) to what is below you: road, railway, water or area.</summary>
    public IReadOnlyDictionary<string, string> BelowKinds { get; init; } = new Dictionary<string, string>
    {
        ["highway"] = "road",
        ["railway"] = "railway",
        ["waterway river"] = "water",
        ["waterway canal"] = "water",
        ["natural water"] = "water",
        ["natural bay"] = "water",
        ["landuse reservoir"] = "water",
        ["water reservoir"] = "water",
        ["water pond"] = "water",
        ["place"] = "area",
    };

    // How many places the guide book holds
    public PlacesPerSource PlacesPerSource { get; init; } = new();

    /// <summary>How that total is shared over the lists.</summary>
    public ListSizes ListSizes { get; init; } = new();

    /// <summary>When there are more places than fit: the best known first, otherwise the closest.</summary>
    public bool NotableFirst { get; init; } = true;

    /// <summary>The big cities this far around you are in the guide book, for "what's that city in the distance?".</summary>
    public double BigCitiesNm { get; init; } = 40;

    // The guide's look and find tools

    /// <summary>Look searches at least this far around the spot, and further when the spot is far away: this share of its distance.</summary>
    public double LookNm { get; init; } = 0.5;

    public double LookShareOfDistance { get; init; } = 0.4;

    public int LookResults { get; init; } = 8;

    public double FindNm { get; init; } = 25;

    public int FindResults { get; init; } = 5;

    // The guide through the API

    /// <summary>After this much quiet the guide may speak up about a place that is just not famous enough.</summary>
    public int LesserKnownAfterSeconds { get; init; } = 5 * 60;

    /// <summary>Recent back-and-forths sent along, so the guide follows the conversation.</summary>
    public int RememberedExchanges { get; init; } = 10;

    /// <summary>Room to spare: the guide's answers are a few sentences. Only Claude is told, see the other adapters.</summary>
    public int LongestAnswerTokens { get; init; } = 2000;

    // Speech recognition

    /// <summary>A recording shorter than this is a tap on the key, not speech.</summary>
    public double ShortestSpeechSeconds { get; init; } = 0.3;

    /// <summary>Whisper's own threshold (0 to 1) for calling a recording silence.</summary>
    public double NoSpeechThreshold { get; init; } = 0.6;
}

public sealed record LookupSeconds(int Map = 1, int Wikipedia = 1, int Borders = 1)
{
    public int Of(LookupKind kind) => kind switch
    {
        LookupKind.Map => Map,
        LookupKind.Wikipedia => Wikipedia,
        _ => Borders,
    };
}

public sealed record PlacesPerSource(int Map = 12, int Wikipedia = 12)
{
    [JsonIgnore]
    public int Total => Map + Wikipedia;

    public int Of(PlaceSource source) => source == PlaceSource.Map ? Map : Wikipedia;
}

public sealed record ListSizes(int AheadNow = 5, int AheadCourse = 6, int Around = 8, int Passed = 5)
{
    [JsonIgnore]
    public int Total => AheadNow + AheadCourse + Around + Passed;

    public int Of(PlaceList list) => list switch
    {
        PlaceList.AheadNow => AheadNow,
        PlaceList.AheadCourse => AheadCourse,
        PlaceList.Around => Around,
        _ => Passed,
    };
}
