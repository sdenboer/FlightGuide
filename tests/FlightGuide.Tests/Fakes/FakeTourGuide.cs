using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.In;

namespace FlightGuide.Tests.Fakes;

/// <summary>Always flying over Utrecht, with the Dom tower around.</summary>
internal sealed class FakeTourGuide : ITourGuide
{
    public GuideBook Current { get; set; } = new()
    {
        Status = "ok",
        Updated = "12:00:00",
        Lat = 52.09,
        Lon = 5.12,
        Around = [new ListedPlace { Name = "Dom Tower", Type = "Wikipedia landmark" }],
    };

    /// <summary>What the guide should speak up about, one after another.</summary>
    public Queue<Story> Stories { get; } = new();

    /// <summary>What happens while the guide picks a place.</summary>
    public Action? WhilePicking { get; set; }

    public int TimesAsked { get; private set; }

    public List<Story> Told { get; } = [];

    public List<Story?> Talked { get; } = [];

    public List<string> Answers { get; } = [];

    public static Story StoryAbout(string name) => 
        new([new ListedPlace { Name = name, Marker = new MapMarker(name, "landmark", MarkerLists.Told, null, Wikipedia: true, 52, 5) }], IsFiller: false);

    /// <summary>What you pressed a key for.</summary>
    public List<CommentaryType> Asked { get; } = [];

    public Story? NextStory(CommentaryType? asked = null)
    {
        TimesAsked++;
        if (asked is not null)
        {
            Asked.Add(asked);
        }

        WhilePicking?.Invoke();
        return Stories.TryPeek(out var story) ? story : null;
    }

    /// <summary>You passed the place before the guide could speak.</summary>
    public bool IsPassed { get; set; }

    public string? OpeningNow(Story story) => IsPassed ? null : story.Opening ?? $"On your left: {story.Places[0].Name}.";

    public ListedPlace? WhereNow(Story story) => new() { Name = story.Places[0].Name, DistNm = 2, Side = "left" };

    /// <summary>The region below, until its article is fetched.</summary>
    public ArticleTitle? Region { get; set; }

    public List<ArticleSection> RegionSections { get; } = [];

    public ArticleTitle? RegionToFetch() => Region;

    public void RememberArticle(ArticleTitle article, IReadOnlyList<ArticleSection> sections)
    {
        Region = null;
        RegionSections.AddRange(sections);
    }

    public void MarkTold(Story story)
    {
        Told.Add(story);
        Stories.TryDequeue(out _);
    }

    public List<RegionChapter> Heard { get; } = [];

    public void MarkHeard(RegionChapter chapter) => Heard.Add(chapter);

    public void GuideIsTalking(Story? story) => Talked.Add(story);

    public void MarkNamed(GuideBook guideBook, string answer) => Answers.Add(answer);

    public GuideBook CurrentGuideBook() => Current;

    public void Update(FlightReading sample)
    {
    }

    public void SimNotRunning(string status)
    {
    }

    public void SetFlightPlan(IReadOnlyList<LatLon> points, int? next)
    {
    }

    public bool IsLookupDue(LookupKind kind) => false;

    public void RunLookup(LookupKind kind)
    {
    }

    public IReadOnlyList<LocalName> LocalNames(IReadOnlyList<ListedPlace>? toldAbout = null) => [];

    /// <summary>Null without a flight.</summary>
    public ListedPlace? PlaceNow(MapMarker marker) => !Current.IsOk() ? null : new ListedPlace { Name = marker.Name, Wikipedia = true, DistNm = 2, Clock = 9, Side = "left" };

    /// <summary>Where the places are that the guide tracks, by name.</summary>
    public Dictionary<string, ListedPlace> Nearby { get; } = [];

    public ListedPlace? SeenNow(ListedPlace place) => Nearby.GetValueOrDefault(place.Name);

    public FlightMap CurrentMap() => FlightMap.Empty;

    public IReadOnlyList<MapMarker> Explore(MapBox box, int zoom) => [];

    public ListedPlace? WhatsNext() => null;

    public IReadOnlyList<ListedPlace> ToldSoFar() => [];

    public TourPlan PlanTour() => TourPlan.Empty;
}
