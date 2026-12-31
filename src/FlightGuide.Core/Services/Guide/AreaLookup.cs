using System.Globalization;
using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.Filters;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Core.Services.Guide;

/// <summary>A peak far ahead that the skyline may mention.</summary>
public sealed record DistantPeak(string Name, LatLon Location, double ElevationFeet, bool HasWikipediaArticle);

/// <summary>
/// What the map lookup found: places along your path, the outlines that only the stories use, the high peaks ahead, the towns all around,
/// the airports close by and what is right below you.
/// </summary>
public sealed record MapFindings(
    IReadOnlyList<Place> Places, IReadOnlyList<Place> StoryOutlines, IReadOnlyList<DistantPeak> Peaks, IReadOnlyList<Place> Towns,
    IReadOnlyList<Place> Airports, IReadOnlyDictionary<string, Place> Below);

/// <summary>The questions the background lookups ask the databases, around a plane.</summary>
internal sealed class AreaLookup(IPlaceStore places, IRegionStore regions, ISelectedFilters filterChoices)
{
    private const double PeakConeExtraDegrees = 20;
    private const int MostDistantPeaks = 40;

    /// <summary>How far around a place the guide tells about its map names are looked up for the voice.</summary>
    private const double NamesAroundPlaceNm = 5;

    /// <summary>What is below you is a road, a railway or water, or an area: that one may be further away.</summary>
    private const string AreaBelow = "area";

    /// <summary>The map filter of the airports and airstrips.</summary>
    private const string AirportsFilter = "airports";

    /// <param name="scoredArticles">The Wikidata numbers of the articles that the guide can tell a story about.</param>
    public MapFindings FindOnMap(FlightReading plane, double course, GuideSettings settings, IReadOnlySet<string> scoredArticles)
    {
        var filters = filterChoices.Current;
        var found = FindMapPlaces(plane, course, settings, filters.SwitchedOn, scoredArticles).ToLookup(place => filters.Keeps(place.Filter));
        return new MapFindings(
            Places: [.. found[true]],
            StoryOutlines: [.. found[false]],
            filters.IsOn("peaks") ? FindDistantPeaks(plane, settings) : [],
            FindNearbyTowns(plane, settings),
            FindNearbyAirports(plane, settings),
            FindBelow(plane, settings));
    }

    /// <summary>
    /// Map places in the search area: those of your ticked filters, and those of the scored articles. An article is one spot, while the
    /// park or canyon it is about can be 100 miles long.
    /// </summary>
    private IEnumerable<Place> FindMapPlaces(
        FlightReading plane, double course, GuideSettings settings, IReadOnlySet<string> ticked, IReadOnlySet<string> scoredArticles)
    {
        var area = AreaFor(plane, course, settings);
        return places.MapPlacesIn(area.Box, ticked, orWikidata: scoredArticles).Where(place => area.Band.Touches(place.Points));
    }

    /// <summary>
    /// Wikipedia articles in the search area, the same area as the map, whatever is ticked: also those that are not listed themselves
    /// give the map's places their fame and story.
    /// </summary>
    public IReadOnlyList<Place> FindWikipediaPlaces(FlightReading plane, double course, GuideSettings settings)
    {
        var area = AreaFor(plane, course, settings);
        return places.WikipediaPlacesIn(area.Box, filterChoices.Current.SwitchedOn)
            .Where(place => area.Band.Touches(place.Points))
            .ToList();
    }

    /// <summary>
    /// The articles that pass your Fame step all around you, wherever you are going: the lists along your path never see what is off
    /// your wing. <see cref="Recommendations"/> and <see cref="BigCities"/> pick from them.
    /// </summary>
    public IReadOnlyList<Place> FindFamousPlaces(FlightReading plane, ActiveFilters filters, GuideSettings settings)
    {
        var box = EarthMath.BoxAround([plane.Position], Math.Max(Recommendations.RadiusNm(settings), settings.BigCitiesNm));
        return places.ScoredPlacesIn(box, filters.Fame.MinimumScore, filters.Tags is null ? double.MaxValue : filters.Fame.TourMinimumScore);
    }

    /// <summary>The articles that pass your Fame step along the whole flight plan: <see cref="RoutePlaces"/> picks from them.</summary>
    public IReadOnlyList<PlaceOnRoute> FindRoutePlaces(RouteQuestion question)
    {
        var found = new Dictionary<string, PlaceOnRoute>();                 // the boxes overlap
        foreach (var box in question.Route.BoxesAround(question.CorridorNm))
        {
            foreach (var article in places.ScoredPlacesIn(box, question.LeastScore, question.LeastTourScore))
            {
                if (!found.ContainsKey(article.Id) && question.Route.AlongNm(article.Points[0], question.CorridorNm) is { } alongNm)
                {
                    found[article.Id] = new PlaceOnRoute(article, alongNm);
                }
            }
        }

        return [.. found.Values];
    }

    public IReadOnlyList<PastArticle> FindPastArticles(FlightReading plane) =>
        places.PastArticlesIn(EarthMath.BoxAround([plane.Position], PastArticle.FarthestNm));

    /// <summary>The cities and towns all around you, whatever is ticked: <see cref="NearbyTowns"/> picks from them.</summary>
    private List<Place> FindNearbyTowns(FlightReading plane, GuideSettings settings)
    {
        var box = EarthMath.BoxAround([plane.Position], settings.NearbyTownsNm);
        return [.. places.MapPlacesAround(box, NearbyTowns.TownsFilter).Where(NearbyTowns.IsTown)];
    }

    /// <summary>The airports where you may be, whatever is ticked: the guide book names the closest one.</summary>
    private IReadOnlyList<Place> FindNearbyAirports(FlightReading plane, GuideSettings settings) =>
        places.MapPlacesAround(EarthMath.BoxAround([plane.Position], settings.AirportNm), AirportsFilter);

    /// <summary>What is right under the plane, from the map with every filter: the road, the water and the area.</summary>
    private Dictionary<string, Place> FindBelow(FlightReading plane, GuideSettings settings)
    {
        var closest = new Dictionary<string, (double DistanceNm, Place Place)>();
        foreach (var place in places.MapPlacesIn(EarthMath.BoxAround([plane.Position], settings.BelowAreaNm), null))
        {
            var kind = KindBelow(place.Type, settings);
            if (kind is null)
            {
                continue;
            }

            var reachNm = kind == AreaBelow ? settings.BelowAreaNm : settings.BelowNm;
            var distanceNm = EarthMath.DistanceToShape(plane.Position, place.Points);
            var closestSoFarNm = closest.TryGetValue(kind, out var known) ? known.DistanceNm : reachNm + 1;
            if (distanceNm <= reachNm && distanceNm < closestSoFarNm)
            {
                closest[kind] = (distanceNm, place);
            }
        }

        return closest.ToDictionary(entry => entry.Key, entry => entry.Value.Place);
    }

    public IReadOnlyList<string> FindMapNames(LatLon spot) =>
        [.. places.MapPlacesIn(EarthMath.BoxAround([spot], NamesAroundPlaceNm), null).Select(place => place.Name).Distinct()];

    public Locality FindWhere(FlightReading plane) => regions.WhereIs(plane.Latitude, plane.Longitude);

    /// <summary>Over the sea no landscapes: their outlines are rough, and go past the coast.</summary>
    public AreasBelow FindAreasBelow(FlightReading plane, Locality region) =>
        new(region, region.IsOverTheSea ? [] : regions.LandscapesAt(plane.Latitude, plane.Longitude));

    /// <summary>The articles about the landscapes, the smallest first, then about the province or state, and then about the country.</summary>
    public IReadOnlyList<Place> FindRegionArticles(AreasBelow areas) =>
        areas.Region.IsOverTheSea ? [] : [.. FindLandscapeArticles(areas.Landscapes), .. FindBorderArticles(areas.Region)];

    /// <summary>
    /// The spot of an article must be in its landscape, because some numbers in the outlines are wrong: Gabon's Crystal Mountains have
    /// the number of a hill in Egypt.
    /// </summary>
    private IEnumerable<Place> FindLandscapeArticles(IReadOnlyList<string> numbers)
    {
        var found = places.LandscapeArticles(numbers);
        return numbers.Select(number => found.FirstOrDefault(article => article.Wikidata == number)).OfType<Place>()
            .Where(article => regions.LandscapesAt(article.Points[0].Latitude, article.Points[0].Longitude).Contains(article.Wikidata!));
    }

    /// <summary>
    /// The articles about the province or state, and then about the country. Only one with the right Wikidata number, or else the right title,
    /// and its spot in that same region counts, so without a certain match there is none. Never an abolished province:
    /// the guide would tell about it as if it still exists.
    /// </summary>
    private IEnumerable<Place> FindBorderArticles(Locality where)
    {
        var regionTitles = RegionTitles.Of(where);
        string[] numbers = [.. new[] { where.Wikidata, where.CountryWikidata }.OfType<string>()];
        var found = places.AreaArticles(numbers, [.. regionTitles, where.Country!]);
        var ofRegion = where.IsAbolished ? null : ArticleOf(where.Wikidata, regionTitles, spot => spot == where);
        var ofCountry = ArticleOf(where.CountryWikidata, [where.Country!], spot => spot.Country == where.Country);
        return new[] { ofRegion, ofCountry }.OfType<Place>();

        // The title still counts: some numbers in the borders are missing or wrong (that of British Columbia is one too high).
        Place? ArticleOf(string? number, IReadOnlyList<string> titles, Func<Locality, bool> isThere)
        {
            var there = found.Where(article => isThere(regions.WhereIs(article.Points[0].Latitude, article.Points[0].Longitude))).ToList();
            return there.FirstOrDefault(article => number is not null && article.Wikidata == number)
                ?? titles.Select(title => there.FirstOrDefault(article => article.Name.Equals(title, StringComparison.OrdinalIgnoreCase)))
                    .FirstOrDefault(article => article is not null);
        }
    }

    /// <summary>OpenStreetMap's elevation is metres, sometimes written as "3,012", "3012 m" or "9880 ft".</summary>
    public static double? ParseElevationMetres(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var firstValue = text.ToLowerInvariant().Replace(",", "").Split(';')[0];
        var number = new string(firstValue.Where(ch => char.IsAsciiDigit(ch) || ch is '.' or '-').ToArray());
        var isNumber = double.TryParse(number, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value);
        if (!isNumber)
        {
            return null;
        }

        return firstValue.Contains("ft") ? value / EarthMath.FeetPerMetre : value;
    }

    /// <summary>
    /// Where the map and Wikipedia lookups look: a band along your track and your course, or all around you
    /// when you are not flying along.
    /// </summary>
    private static SearchArea AreaFor(FlightReading plane, double course, GuideSettings settings)
    {
        var here = plane.Position;
        var storiesNm = settings.SpeaksUp ? StoryReach.Of(settings.StoryDistance).FarthestNm(plane) : 0;      // the guide speaks up about what is this close
        var aroundNm = Math.Max(settings.AroundNm, storiesNm);
        if (!plane.IsMoving(settings))
        {
            return new SearchArea(new FlightCorridor([here], settings.GroundAroundNm), EarthMath.BoxAround([here], settings.GroundAroundNm));
        }

        LatLon[] path = [EarthMath.Project(here, plane.TrackDegrees, settings.LookupAheadNm), here, EarthMath.Project(here, course, settings.LookupAheadNm)];
        return new SearchArea(new FlightCorridor(path, aroundNm), EarthMath.BoxAround(path, aroundNm));
    }

    private List<DistantPeak> FindDistantPeaks(FlightReading plane, GuideSettings settings)
    {
        var groundMetres = (plane.AltitudeFeet - plane.HeightAboveGroundFeet) / EarthMath.FeetPerMetre;
        var minElevationMetres = groundMetres + settings.SkylineMinRiseMetres;
        var peaks = new List<DistantPeak>();
        foreach (var peak in places.MapPeaksIn(EarthMath.BoxAround([plane.Position], settings.SkylineNm)))
        {
            var elevationMetres = ParseElevationMetres(peak.ElevationText);
            var isInTheCone = plane.See(peak.Location).IsOffTheNose(settings.SkylineHalfAngleDegrees + PeakConeExtraDegrees);
            if (elevationMetres.GetValueOrDefault() != 0 && elevationMetres >= minElevationMetres && isInTheCone)
            {
                peaks.Add(new DistantPeak(peak.Name, peak.Location, elevationMetres.Value * EarthMath.FeetPerMetre, peak.HasWikipediaArticle));
            }
        }

        return peaks.OrderByDescending(peak => peak.ElevationFeet).Take(MostDistantPeaks).ToList();
    }

    /// <summary>"road", "railway", "water" or "area" for an OpenStreetMap type, or null when it is none of them.</summary>
    private static string? KindBelow(string type, GuideSettings settings)
    {
        if (settings.BelowKinds.TryGetValue(type, out var kind))
        {
            return kind;
        }

        return settings.BelowKinds.GetValueOrDefault(type.Split(' ')[0]);
    }

    private sealed record SearchArea(FlightCorridor Band, MapBox Box);
}
