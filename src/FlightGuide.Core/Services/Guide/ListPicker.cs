using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>A place that belongs in one of the lists, if there is room.</summary>
/// <param name="Rank">Its place in the list, lowest first: a distance, or how long ago for the passed ones.</param>
/// <param name="Key">The same for every place that is the same place (<see cref="SamePlaces"/>).</param>
/// <param name="Score">How famous its article is; 0 without one.</param>
/// <param name="Spot">Where it is closest to the plane.</param>
/// <param name="WikipediaLink">The page of its article, when it is known.</param>
internal sealed record ListCandidate(PlaceList List, double Rank, ListedPlace Item, Place Place, string Key, double Score, LatLon Spot, string? WikipediaLink);

/// <summary>
/// Fills each list, showing each name only once across all lists. Which places make it in: with NotableFirst the
/// ones with the highest score (then those with an article at all), otherwise the closest. The list itself is in order of
/// distance (or time). PlacesPerSource gives the map and Wikipedia each their own room, and the lists grow or
/// shrink with that total. Room one source leaves empty goes to the other, but never to a source set to 0.
/// </summary>
internal sealed class ListPicker(GuideSettings settings)
{
    private static readonly PlaceList[] AllLists = Enum.GetValues<PlaceList>();

    private readonly Dictionary<PlaceSource, int> room = new()
    {
        [PlaceSource.Map] = settings.PlacesPerSource.Map,
        [PlaceSource.Wikipedia] = settings.PlacesPerSource.Wikipedia,
    };

    private readonly Dictionary<PlaceList, List<ListCandidate>> picked = AllLists.ToDictionary(list => list, _ => new List<ListCandidate>());
    private readonly HashSet<string> shown = [];

    public PlaceListsResult Pick(IReadOnlyList<ListCandidate> candidates)
    {
        var bestFirst = BestFirst(candidates).ToLookup(candidate => candidate.List);
        var scale = (double)settings.PlacesPerSource.Total / settings.ListSizes.Total;
        Fill(bestFirst, scale, TakeOwnRoom);
        Fill(bestFirst, scale, TakeSpareRoom);
        return new PlaceListsResult(
            InOrder(PlaceList.AheadNow), InOrder(PlaceList.AheadCourse), InOrder(PlaceList.Around), InOrder(PlaceList.Passed),
            [.. AllLists.SelectMany(Markers)], shown);
    }

    private void Fill(ILookup<PlaceList, ListCandidate> bestFirst, double scale, Func<PlaceSource, bool> takeRoom)
    {
        foreach (var list in AllLists)
        {
            var size = (int)Math.Round(settings.ListSizes.Of(list) * scale);
            foreach (var candidate in bestFirst[list])
            {
                var name = PlaceNames.Simplify(candidate.Item.Name);
                var isShown = shown.Contains(name) || shown.Contains(candidate.Key);
                if (!isShown && picked[list].Count < size && takeRoom(candidate.Place.Source))
                {
                    shown.Add(name);
                    shown.Add(candidate.Key);
                    picked[list].Add(candidate);
                }
            }
        }
    }

    private bool TakeOwnRoom(PlaceSource source)
    {
        if (room[source] <= 0)
        {
            return false;
        }

        room[source]--;
        return true;
    }

    private bool TakeSpareRoom(PlaceSource source)
    {
        if (settings.PlacesPerSource.Of(source) <= 0 || room.Values.Sum() <= 0)
        {
            return false;
        }

        var sourceWithMostRoom = room[PlaceSource.Map] >= room[PlaceSource.Wikipedia] ? PlaceSource.Map : PlaceSource.Wikipedia;
        room[sourceWithMostRoom]--;
        return true;
    }

    private IEnumerable<ListCandidate> BestFirst(IReadOnlyList<ListCandidate> candidates)
    {
        var ordered = settings.NotableFirst
            ? candidates.OrderByDescending(candidate => candidate.Score).ThenBy(candidate => candidate.Item.Wikipedia != true)
            : candidates.OrderBy(_ => 0);
        return ordered
            .ThenBy(candidate => Math.Round(candidate.Rank, 1))
            .ThenBy(candidate => candidate.Place.Source == PlaceSource.Wikipedia);       // on a tie, the map feature over its article
    }

    private List<ListedPlace> InOrder(PlaceList list) =>
        [.. picked[list].OrderBy(candidate => candidate.Rank).Select(candidate => candidate.Item)];

    private IEnumerable<MapMarker> Markers(PlaceList list) => picked[list].OrderBy(candidate => candidate.Rank).Select(candidate =>
    {
        var (place, spot) = (candidate.Place, candidate.Spot.Rounded());
        return new MapMarker(
            place.Name, place.Type, MarkerListOf(list), place.Filter, candidate.Item.Wikipedia == true, spot.Latitude, spot.Longitude, place.Id,
            candidate.Item.About, WikipediaLink: candidate.WikipediaLink);
    });

    private static string MarkerListOf(PlaceList list) => list switch
    {
        PlaceList.AheadNow => MarkerLists.AheadNow,
        PlaceList.AheadCourse => MarkerLists.AheadCourse,
        PlaceList.Around => MarkerLists.Around,
        _ => MarkerLists.Passed,
    };
}
