using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>Places that a test hands over, and a count of how often each database was asked.</summary>
internal sealed class FakePlaceStore : IPlaceStore
{
    public List<Place> MapPlaces { get; } = [];

    public List<Place> WikipediaPlaces { get; } = [];

    public List<MapPeak> Peaks { get; } = [];

    public Exception? MapFailure { get; set; }

    public Exception? WikipediaFailure { get; set; }

    public int MapAsked { get; private set; }

    public int WikipediaAsked { get; private set; }

    public int AreaArticlesAsked { get; private set; }

    /// <summary>Puts places in the map or in Wikipedia, by their source.</summary>
    public void Add(params Place[] places)
    {
        MapPlaces.AddRange(places.Where(place => place.Source == PlaceSource.Map));
        WikipediaPlaces.AddRange(places.Where(place => place.Source == PlaceSource.Wikipedia));
    }

    public IReadOnlyList<Place> MapPlacesIn(MapBox box, IReadOnlySet<string>? filterIds, string? nameContains = null, IReadOnlySet<string>? orWikidata = null)
    {
        MapAsked++;
        return MapFailure is null ? MapPlaces : throw MapFailure;
    }

    public IReadOnlyList<Place> MapPlacesAround(MapBox box, string filterId) => MapPlacesIn(box, new HashSet<string> { filterId });

    public IReadOnlyList<MapPeak> MapPeaksIn(MapBox box) => Peaks;

    public IReadOnlyList<Place> WikipediaPlacesIn(MapBox box, IReadOnlySet<string>? ticked, string? nameContains = null)
    {
        WikipediaAsked++;
        return WikipediaFailure is null ? WikipediaPlaces : throw WikipediaFailure;
    }

    public IReadOnlyList<Place> ArticlesOf(IReadOnlyList<ListedPlace> places, MapBox box) =>
        [.. WikipediaPlaces.Where(article => places.Any(place => place.Name == article.Name || (place.Wikidata is not null && place.Wikidata == article.Wikidata)))];

    public IReadOnlyList<Place> AreaArticles(IReadOnlyList<string> numbers, IReadOnlyList<string> titles)
    {
        AreaArticlesAsked++;
        return [.. WikipediaPlaces.Where(article => article.Kind == PlaceKind.Area
            && (numbers.Contains(article.Wikidata) || titles.Contains(article.Name, StringComparer.OrdinalIgnoreCase)))];
    }

    public List<PastArticle> PastArticles { get; } = [];

    public IReadOnlyList<PastArticle> PastArticlesIn(MapBox box) => PastArticles;

    public IReadOnlyList<Place> LandscapeArticles(IReadOnlyList<string> numbers) =>
        [.. WikipediaPlaces.Where(article => article.Kind is PlaceKind.Area or PlaceKind.Sight && numbers.Contains(article.Wikidata))];

    public IReadOnlyList<Place> ScoredPlacesIn(MapBox box, double leastScore, double leastTourScore)
    {
        if (WikipediaFailure is not null)
        {
            throw WikipediaFailure;
        }

        return [.. WikipediaPlaces.Where(place =>
            (place.Score > 0 && place.Score >= leastScore) || (place.TourScore > 0 && place.TourScore >= leastTourScore))];
    }
}
