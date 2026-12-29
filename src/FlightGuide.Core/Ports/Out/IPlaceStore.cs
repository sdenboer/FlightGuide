using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Ports.Out;

/// <summary>The places of the map and of Wikipedia, in the local databases.</summary>
public interface IPlaceStore
{
    /// <summary>
    /// Every map place whose outline touches the box, from these filters (null: every filter).
    /// With <paramref name="nameContains"/>, only places whose name contains it. With <paramref name="orWikidata"/>, also the places with
    /// one of these Wikidata numbers, whatever their filter.
    /// </summary>
    /// <exception cref="DataNotBuiltException">The map has not been built yet.</exception>
    IReadOnlyList<Place> MapPlacesIn(MapBox box, IReadOnlySet<string>? filterIds, string? nameContains = null, IReadOnlySet<string>? orWikidata = null);

    /// <summary>
    /// The same as <see cref="MapPlacesIn"/> with only this filter, for a box around the plane that is asked for every second: what was found
    /// in the seconds before is used again.
    /// </summary>
    /// <exception cref="DataNotBuiltException">The map has not been built yet.</exception>
    IReadOnlyList<Place> MapPlacesAround(MapBox box, string filterId);

    /// <summary>Named peaks and volcanoes with an elevation in the box.</summary>
    /// <exception cref="DataNotBuiltException">The map has not been built yet.</exception>
    IReadOnlyList<MapPeak> MapPeaksIn(MapBox box);

    /// <summary>
    /// Every Wikipedia article in the box. The <paramref name="ticked"/> filters (null: all) only decide which event filter an event is
    /// filed under. With <paramref name="nameContains"/>, only articles whose title contains it.
    /// </summary>
    /// <exception cref="DataNotBuiltException">Wikipedia has not been built yet, or has no fame scores yet.</exception>
    IReadOnlyList<Place> WikipediaPlacesIn(MapBox box, IReadOnlySet<string>? ticked, string? nameContains = null);

    /// <summary>
    /// The Wikipedia articles in the box, of every filter, with at least this score, or with at least this score on the tours they fit;
    /// never one that scores 0 on both.
    /// </summary>
    /// <exception cref="DataNotBuiltException">Wikipedia has not been built yet, or has no fame scores yet.</exception>
    IReadOnlyList<Place> ScoredPlacesIn(MapBox box, double leastScore, double leastTourScore);

    /// <summary>The Wikipedia articles in the box that may be about these places: the same Wikidata number, or the same name.</summary>
    /// <exception cref="DataNotBuiltException">Wikipedia has not been built yet, or has no fame scores yet.</exception>
    IReadOnlyList<Place> ArticlesOf(IReadOnlyList<ListedPlace> places, MapBox box);

    /// <summary>
    /// The English articles with one of these Wikidata numbers, or one of these titles in any case, that are about a whole area: a province,
    /// a country.
    /// </summary>
    /// <exception cref="DataNotBuiltException">Wikipedia has not been built yet, or has no fame scores yet.</exception>
    IReadOnlyList<Place> AreaArticles(IReadOnlyList<string> numbers, IReadOnlyList<string> titles);

    /// <summary>The English articles in the box about the past; none when Wikipedia was built before FlightGuide marked them.</summary>
    /// <exception cref="DataNotBuiltException">Wikipedia has not been built yet.</exception>
    IReadOnlyList<PastArticle> PastArticlesIn(MapBox box);

    /// <summary>The English articles with one of these Wikidata numbers that the guide may tell about: a landscape is an area or a sight.</summary>
    /// <exception cref="DataNotBuiltException">Wikipedia has not been built yet, or has no fame scores yet.</exception>
    IReadOnlyList<Place> LandscapeArticles(IReadOnlyList<string> numbers);
}
