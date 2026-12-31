using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Ports.In;

/// <summary>What drives the tour guide: samples from the sim in, the guide book out.</summary>
public interface ITourGuide
{
    /// <summary>The latest reading of the sim, once a second.</summary>
    void Update(FlightReading sample);

    /// <summary>The sim is not running (or not ready): the guide book says so.</summary>
    void SimNotRunning(string status);

    /// <summary>The points of the flight plan in the plane's GPS, in order: the toolbar panel reads it there. Empty without a plan.</summary>
    /// <param name="next">The place in the points of the one you fly to, or null when the GPS does not make that clear.</param>
    void SetFlightPlan(IReadOnlyList<LatLon> points, int? next);

    /// <summary>Is it time for this lookup? How often is set in the settings.</summary>
    bool IsLookupDue(LookupKind kind);

    /// <summary>Asks the databases about the area around the latest sample. A failing lookup is reported in the guide book.</summary>
    void RunLookup(LookupKind kind);

    GuideBook CurrentGuideBook();

    /// <summary>The names the guide may say, with their language, so the voice can say them the local way.</summary>
    /// <param name="toldAbout">The places of the story or answer: map names near them count too.</param>
    IReadOnlyList<LocalName> LocalNames(IReadOnlyList<ListedPlace>? toldAbout = null);

    /// <summary>The places of the latest guide book with their spots, for the page's map. Empty before the first guide book.</summary>
    FlightMap CurrentMap();

    /// <summary>The place of this marker, as it is seen from the plane now. Null without a flight.</summary>
    ListedPlace? PlaceNow(MapMarker marker);

    /// <summary>
    /// The side and distance of this place from the plane now. Null without a flight, or when it is not among the places found nearby.
    /// </summary>
    ListedPlace? SeenNow(ListedPlace place);

    /// <summary>
    /// The places of your ticked filters in this part of the map, to explore by scrolling: more of them the closer you zoom in.
    /// They are only for the map; they are not in the guide book until you pick one.
    /// </summary>
    IReadOnlyList<MapMarker> Explore(MapBox box, int zoom);

    /// <summary>What the guide should speak up about now, or null for silence.</summary>
    /// <param name="asked">You pressed the key for this: then it does not wait for a pause to be over.</param>
    Story? NextStory(CommentaryType? asked = null);

    /// <summary>What FlightGuide says itself before the AI's part of this story: where the place is now. Null when you have passed it.</summary>
    string? OpeningNow(Story story);

    /// <summary>The first place of this story, as it is seen from the plane now. Null without a flight.</summary>
    ListedPlace? WhereNow(Story story);

    /// <summary>
    /// The article about a landscape, province, state or country below you, or about what happened in this part of the world, that still has
    /// to be fetched. Null when there is none.
    /// </summary>
    ArticleTitle? RegionToFetch();

    /// <summary>That article. Without it the guide does not speak up about it.</summary>
    void RememberArticle(ArticleTitle article, IReadOnlyList<ArticleSection> sections);

    /// <summary>The guide has told about these places (or had nothing true to say about them): never speak up about them again this flight.</summary>
    void MarkTold(Story story);

    /// <summary>You heard this story from the area to the end, or nearly: on the next flights the ones you did not hear come first.</summary>
    void MarkHeard(RegionChapter chapter);

    /// <summary>The guide is talking, or has just finished: this story, or an answer to the pilot when it is null. The pause starts here.</summary>
    void GuideIsTalking(Story? story);

    /// <summary>The places from the guide book that the guide named in this answer count as told too.</summary>
    void MarkNamed(GuideBook guideBook, string answer);

    /// <summary>The best place ahead that the guide has not told about yet, or null when there is none.</summary>
    ListedPlace? WhatsNext();

    /// <summary>What the guide has told about this flight, in order, with how many minutes ago.</summary>
    IReadOnlyList<ListedPlace> ToldSoFar();

    /// <summary>A tour past the best Recommendations that the guide has not told about yet. Empty when there are none.</summary>
    TourPlan PlanTour();
}
