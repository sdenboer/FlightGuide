using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.Guide;
using FlightGuide.Data;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests;

/// <summary>A tour guide with fake clock, settings, places and regions, flying north from a spot in Utah.</summary>
internal sealed class TestGuide
{
    public static readonly LatLon Start = new(37.0, -113.0);

    /// <summary>The numbers of the fame score, as they are in the app.</summary>
    public static readonly FameRules Rules = FameFile.Load();

    public static readonly LocalLanguages Languages = LanguagesFile.Load();

    public FakeClock Clock { get; } = new();

    public FakeSettings Settings { get; } = new();

    public FakePlaceStore Places { get; } = new();

    public FakeRegionStore Regions { get; } = new();

    public FakeHeardStories Heard { get; } = new();

    public FakeArticleTexts Articles { get; } = new();

    public TourGuide Guide { get; private set; } = null!;

    public TestGuide() => StartTheApp();

    /// <summary>Again: the guide only knows what is saved.</summary>
    public void StartTheApp() => Guide = new TourGuide(Clock, Settings, Settings, Places, Regions, Rules, Languages, Heard);

    /// <summary>A spot this far from the start, on this bearing.</summary>
    public static LatLon Point(double distanceNm, double bearingDegrees) => EarthMath.Project(Start, bearingDegrees, distanceNm);

    /// <summary>A reading of the sim, flying along the track at 6,000 ft with the plane 1,000 ft above the ground.</summary>
    public static FlightReading Sample(LatLon at, double track, double speedKnots = 120.0, double? heading = null) =>
        new(at.Latitude, at.Longitude, 6000, 1000, heading ?? track, track, speedKnots, OnGround: false);

    public static Place MapPlace(string id, string name, string type, params LatLon[] points) =>
        new(id, name, type, PlaceSource.Map, null, points, HasWikipediaArticle: false);

    /// <summary>An article with a precise type about something to see, unless you say otherwise.</summary>
    public static Place WikipediaPlace(string id, string name, string type, LatLon point, double score = 0, string? kind = PlaceKind.Sight, bool broad = false) =>
        new(id, name, type, PlaceSource.Wikipedia, null, [point], HasWikipediaArticle: true, Kind: kind, Score: score, HasBroadType: broad);

    /// <summary>The plane is here; the guide looks around once with both databases, as the lookups do every second.</summary>
    public void Fly(FlightReading sample)
    {
        Guide.Update(sample);
        LookAround();
    }

    public void LookAround()
    {
        Guide.RunLookup(LookupKind.Map);
        Guide.RunLookup(LookupKind.Wikipedia);
        FetchRegions();
    }

    /// <summary>As <see cref="PlaceFacts"/> does in the background.</summary>
    private void FetchRegions()
    {
        while (Guide.RegionToFetch() is { } article)
        {
            Guide.RememberArticle(article, Articles.FetchEverySection(article));
        }
    }

    public IEnumerable<string> Names(IEnumerable<ListedPlace>? list) => (list ?? []).Select(place => place.Name);
}
