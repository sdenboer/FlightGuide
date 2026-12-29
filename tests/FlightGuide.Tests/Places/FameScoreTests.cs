using System.Globalization;
using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Data;

namespace FlightGuide.Tests.Places;

/// <summary>One line of fame-check.csv: a place with its score, worked out before the code was written.</summary>
internal sealed record ReferencePlace(
    string Wikidata, string Title, LatLon Where, string Kind, double Views, long Population, double Boost, double Score, double TourScore,
    IReadOnlyList<string> Tours, bool OnAtlasObscura, bool OrdinaryTown)
{
    private static readonly Lazy<IReadOnlyList<ReferencePlace>> Read = new(() => [.. File.ReadLines(TestFiles.Source("FlightGuide.Builds", "Fame", "fame-check.csv")).Skip(1).Select(Parse)]);

    public static IReadOnlyList<ReferencePlace> All => Read.Value;

    /// <summary>A title may have commas, and is then between quotes.</summary>
    private static ReferencePlace Parse(string line)
    {
        var cells = line.Split(',');
        var afterTitle = cells[^11..];
        var title = string.Join(',', cells[1..^11]);
        title = title.StartsWith('"') ? title[1..^1].Replace("\"\"", "\"") : title;
        double Number(int cell) => double.Parse(afterTitle[cell], CultureInfo.InvariantCulture);
        return new ReferencePlace(
            cells[0], title, new LatLon(Number(0), Number(1)), afterTitle[2], Number(3), (long)Number(4), Number(5), Number(6), Number(7),
            afterTitle[8].Split('|', StringSplitOptions.RemoveEmptyEntries), afterTitle[9] == "1", afterTitle[10] == "1");
    }
}

public class FameScoreTests
{
    private static readonly FameRules Rules = FameFile.Load();

    [Fact]
    public void Every_reference_place_gets_its_score()
    {
        var wrong = ReferencePlace.All.Where(place =>
            Math.Abs(FameScore.Score(place.Kind, place.Views, place.Population, place.Boost, Rules) - place.Score) > Math.Max(1, place.Score * 0.001)).ToList();

        Assert.Equal(17_602, ReferencePlace.All.Count);
        Assert.Empty(wrong);
    }

    [Fact]
    public void Every_reference_town_is_ordinary_or_not()
    {
        Assert.DoesNotContain(ReferencePlace.All, place => FameScore.IsOrdinaryTown(place.Kind, place.Views, place.Population, Rules.Town) != place.OrdinaryTown);
    }

    [Fact]
    public void Every_reference_place_gets_its_score_on_a_tour()
    {
        var onATour = ReferencePlace.All.Where(place => place.Tours.Any(tour => tour != PlaceKind.CuriositiesTag)).ToList();

        // Whether a place of kind "no" is an event is not in the file, so either is fine for those.
        var wrong = onATour.Where(place => !new[] { false, true }.Any(isEvent => (!isEvent || Rules.CountsAs[place.Kind] == 0)
            && Math.Abs(Math.Max(place.Score, FameScore.TourScore(place.Kind, place.Views, place.Boost, isEvent, Rules)) - place.TourScore) <= Math.Max(1, place.TourScore * 0.001))).ToList();

        Assert.True(onATour.Count > 5000);
        Assert.Empty(wrong);
    }

    [Fact]
    public void Twice_as_many_readers_everywhere_changes_no_score()
    {
        var views = ReferencePlace.All.Select(place => place.Views).ToList();
        var rules = Rules.Yardstick;

        var once = FameScore.YardstickFactor(views, rules);
        var twice = FameScore.YardstickFactor(views.Select(count => count * 2), rules);

        Assert.All(ReferencePlace.All.Take(500), place => Assert.Equal(
            FameScore.Score(place.Kind, place.Views * once, place.Population, place.Boost, Rules),
            FameScore.Score(place.Kind, place.Views * 2 * twice, place.Population, place.Boost, Rules), 3));
    }

    [Fact]
    public void The_tenth_most_viewed_place_within_40_nm_sets_the_boost()
    {
        var here = new LatLon(52, 5);
        var near = Enumerable.Range(1, 10).Select(number => (new LatLon(52 + (number * 0.05), 5), 10_000.0 * number)).ToList();
        var far = (new LatLon(52.7, 5), 900_000.0);                    // 42 nm north

        Assert.Equal(10_000, new ViewsAround([.. near, far], Rules.Boost).At(here));
        Assert.Equal(5_000, new ViewsAround(near.Take(9), Rules.Boost).At(here));                            // fewer than ten
        Assert.Equal(1, FameScore.Boost(PlaceKind.Town, 5_000, Rules.Boost));
        Assert.Equal(4.757, FameScore.Boost(PlaceKind.Sight, 5_000, Rules.Boost), 3);
        Assert.Equal(1, FameScore.Boost(PlaceKind.Sight, 900_000, Rules.Boost));
    }

    [Fact]
    public void Places_on_both_sides_of_the_date_line_count()
    {
        var places = Enumerable.Range(0, 10).Select(number => (new LatLon(-17, number % 2 == 0 ? 179.9 : -179.9), 20_000.0));

        Assert.Equal(20_000, new ViewsAround(places, Rules.Boost).At(new LatLon(-17, 180)));
    }

    // ----- fame.json
    [Fact]
    public void Every_number_comes_from_the_file()
    {
        foreach (var path in NumbersIn(JsonNode.Parse(FameFile.Text())!.AsObject(), []))
        {
            var changed = JsonNode.Parse(FameFile.Text())!;
            var parent = path[..^1].Aggregate(changed, (node, name) => node[name]!);
            parent.AsObject().Remove(path[^1]);

            var problem = Assert.Throws<InvalidOperationException>(() => FameFile.Parse(changed.ToJsonString()));

            Assert.Contains(path[^1], problem.Message);
        }
    }

    [Fact]
    public void A_wikidata_number_that_is_none_is_refused()
    {
        var problem = Assert.Throws<InvalidOperationException>(() => FameFile.Parse(FameFile.Text().Replace("\"Q4022\"", "\"P4022\"")));

        Assert.Contains("P4022", problem.Message);
    }

    [Fact]
    public void The_order_of_the_kinds_is_the_order_of_the_file()
    {
        Assert.Equal(
            ["river", "town", "sight", "airport", "sport", "station", "hotel", "shop", "university", "hospital", "prison", "area", "no"],
            Rules.Kinds.Select(kind => kind.Name));
    }

    private static IEnumerable<string[]> NumbersIn(JsonObject json, string[] path) => json.SelectMany(entry => entry.Value switch
    {
        JsonObject inner => NumbersIn(inner, [.. path, entry.Key]),
        JsonValue value when value.GetValueKind() == System.Text.Json.JsonValueKind.Number => [[.. path, entry.Key]],
        _ => Enumerable.Empty<string[]>(),
    });
}
