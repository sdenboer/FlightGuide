using FlightGuide.Core.Domain.Geography;

namespace FlightGuide.Data;

/// <summary>
/// The peaks, the towns or the airports of a wider area than was asked for. Finding them means going through every place in the box, more than
/// 100,000 near a big city, and the lookup asks every second. So it searches again only when the plane leaves that area, or when the map
/// file changes.
/// </summary>
internal sealed class SearchedArea<T>
{
    /// <summary>On each side, of the area that was asked for: 10 nm more around the 80 of the peaks.</summary>
    private const double WiderByShare = 0.125;

    private readonly Lock gate = new();
    private MapFileVersion version;
    private MapBox searched;
    private IReadOnlyList<OnMap<T>>? found;

    /// <param name="search">Finds everything that touches a box, always in the order of the map's index.</param>
    public IReadOnlyList<T> In(MapBox box, MapFileVersion current, Func<MapBox, IReadOnlyList<OnMap<T>>> search)
    {
        lock (gate)
        {
            if (found is null || current != version || !Contains(searched, box))
            {
                var wider = Wider(box);
                found = search(wider);
                (searched, version) = (wider, current);
            }

            return [.. found.Where(one => Touches(one.Box, box)).Select(one => one.Item)];
        }
    }

    private static MapBox Wider(MapBox box)
    {
        var latitude = (box.MaxLatitude - box.MinLatitude) * WiderByShare;
        var longitude = (box.MaxLongitude - box.MinLongitude) * WiderByShare;
        return new MapBox(box.MinLatitude - latitude, box.MaxLatitude + latitude, box.MinLongitude - longitude, box.MaxLongitude + longitude);
    }

    private static bool Contains(MapBox outer, MapBox inner) =>
        outer.MinLatitude <= inner.MinLatitude && outer.MaxLatitude >= inner.MaxLatitude
        && outer.MinLongitude <= inner.MinLongitude && outer.MaxLongitude >= inner.MaxLongitude;

    /// <summary>The same comparison as the map's index makes.</summary>
    private static bool Touches(MapBox item, MapBox box) =>
        item.MaxLatitude >= box.MinLatitude && item.MinLatitude <= box.MaxLatitude
        && item.MaxLongitude >= box.MinLongitude && item.MinLongitude <= box.MaxLongitude;
}

/// <param name="Box">As the map's index has it: rounded outwards a little.</param>
internal sealed record OnMap<T>(T Item, MapBox Box);
