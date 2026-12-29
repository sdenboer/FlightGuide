using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Data;

namespace FlightGuide.Tests.Data;

/// <summary>What is remembered of the big outlines, and when it is forgotten.</summary>
public class BigOutlinesTests
{
    private static readonly MapFileVersion Map = new(new DateTime(2026, 12, 25), 1000);

    private readonly BigOutlines outlines = new();

    [Fact]
    public void A_small_outline_is_not_remembered()
    {
        Find(1, BigOutlines.BigFromPoints - 1);
        Find(2, BigOutlines.BigFromPoints);

        Assert.Equal([2], outlines.ForQuestion(Map).Keys);
    }

    [Fact]
    public void Never_more_points_than_the_limit()
    {
        for (var row = 1; row <= 50; row++)
        {
            Find(row, 90_000);

            Assert.InRange(outlines.Points, 90_000, BigOutlines.MostPoints);
            Assert.Equal(outlines.Points, outlines.ForQuestion(Map).Values.Sum(place => place.Points.Count));
        }

        Find(99, BigOutlines.MostPoints + 1);
        Assert.DoesNotContain(99, outlines.ForQuestion(Map).Keys);
    }

    [Fact]
    public void The_same_place_counts_once()
    {
        Find(1, 700);
        Find(1, 700);

        Assert.Equal(700, outlines.Points);
    }

    [Fact]
    public void Forgotten_when_no_question_finds_it_any_more()
    {
        Find(1, 700);
        for (var question = 0; question < BigOutlines.ForgottenAfterQuestions; question++)
        {
            Assert.Contains(1, outlines.ForQuestion(Map).Keys);
        }

        Assert.Empty(outlines.ForQuestion(Map));
        Assert.Equal(0, outlines.Points);
    }

    [Fact]
    public void Everything_is_forgotten_when_the_map_file_changes()
    {
        Find(1, 700);

        Assert.Empty(outlines.ForQuestion(Map with { Size = 1001 }));
        Assert.Equal(0, outlines.Points);
    }

    [Fact]
    public void A_place_from_before_the_change_is_not_remembered()
    {
        outlines.ForQuestion(Map with { Size = 1001 });

        outlines.Found(Map, 1, PlaceWith(700));

        Assert.Equal(0, outlines.Points);
    }

    /// <summary>A question that finds this place, as the store does it.</summary>
    private void Find(long row, int points)
    {
        outlines.ForQuestion(Map);
        outlines.Found(Map, row, PlaceWith(points));
    }

    private static Place PlaceWith(int points) =>
        new("osm:relation:1", "Island", "place island", PlaceSource.Map, "islands", new LatLon[points], HasWikipediaArticle: false);
}
