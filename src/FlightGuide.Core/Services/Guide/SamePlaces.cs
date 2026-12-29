using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Guide;

/// <summary>
/// Which places are the same place: the key of a map place and its Wikipedia article is the same, so they share the article's
/// fame and are listed once. A map place with a Wikidata number goes with the article of that number, whatever its name ("Arnhem" and
/// "Gemeente Arnhem"). Otherwise the (simplified) name decides, but only close by: the Arc de Triomphe of a miniature park, or one of
/// the ten mountains called Schwarzhorn, is another place. And when the only articles of its name are about other things (other
/// Wikidata numbers), it goes with none of them.
/// </summary>
internal sealed class SamePlaces
{
    private readonly Dictionary<string, string> keyByWikidata = [];
    private readonly Dictionary<string, string> keyByArticleId = [];
    private readonly Dictionary<string, List<Namesake>> articlesByName = [];

    public SamePlaces(IEnumerable<Place> places)
    {
        foreach (var article in places.Where(place => place.Source == PlaceSource.Wikipedia))
        {
            var name = PlaceNames.Simplify(article.Name);
            if (!articlesByName.TryGetValue(name, out var namesakes))
            {
                articlesByName[name] = namesakes = [];
            }

            var key = Closest(namesakes, article) is { } same && Namesakes.AreSamePlace(same.Spot, article.Points) ? same.Key
                : namesakes.Count == 0 ? name
                : $"{name} {article.Id}";
            namesakes.Add(new Namesake(key, article.Points[0], article.Wikidata is not null));
            keyByArticleId[article.Id] = key;
            if (article.Wikidata is { } number)
            {
                keyByWikidata.TryAdd(number, key);
            }
        }
    }

    public string KeyOf(Place place)
    {
        var name = PlaceNames.Simplify(place.Name);
        if (place.Source == PlaceSource.Wikipedia)
        {
            return keyByArticleId.GetValueOrDefault(place.Id, name);
        }

        if (place.Wikidata is { } number && keyByWikidata.TryGetValue(number, out var key))
        {
            return key;
        }

        if (!articlesByName.TryGetValue(name, out var namesakes))
        {
            return name;
        }

        var areArticlesAboutOtherPlaces = place.Wikidata is not null && namesakes.All(article => article.HasNumber);
        var closest = Closest(namesakes, place)!.Value;
        var isTheSame = !areArticlesAboutOtherPlaces && Namesakes.AreSamePlace(closest.Spot, place.Points);
        return isTheSame ? closest.Key : $"{name} without an article";
    }

    private static Namesake? Closest(List<Namesake> namesakes, Place place) => namesakes.Count == 0
        ? null
        : namesakes.MinBy(article => EarthMath.DistanceToShape(article.Spot, place.Points));

    private readonly record struct Namesake(string Key, LatLon Spot, bool HasNumber);
}
