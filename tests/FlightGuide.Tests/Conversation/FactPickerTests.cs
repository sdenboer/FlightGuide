using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Tests.Conversation;

/// <summary>Which places a question is most likely about.</summary>
public class FactPickerTests
{
    private static readonly GuideBook GuideBook = new()
    {
        Status = "ok",
        Updated = "12:00:00",
        Around =
        [
            Place("Left Mill", 1.0, clock: 9),
            Place("Right Castle", 2.0, clock: 3, fame: "national"),
            Place("No Article", 0.1, clock: 9) with { Wikipedia = null },
        ],
        AheadNow = [Place("Big Tower", 4.0, clock: 12, fame: "famous")],
        Recommendations = [Place("Far Palace", 25, clock: 11, fame: "famous")],
    };

    private static ListedPlace Place(string name, double distance, int clock, string? fame = null) =>
        new() { Name = name, Wikipedia = true, DistNm = distance, Clock = clock, Side = Sides.Of(clock * 30), Fame = fame };

    private static string[] Pick(string question, string lastAnswer = "", params ListedPlace[] flownPast)
    {
        var bestFirst = FactPicker.BestFirst(GuideBook);
        return [.. FactPicker.ForQuestion(question, lastAnswer, bestFirst, [.. bestFirst, .. flownPast]).Select(place => place.Name)];
    }

    [Fact]
    public void Near_and_famous_comes_first_and_far_away_last()
    {
        Assert.Equal(["Big Tower", "Right Castle", "Left Mill", "Far Palace"], Pick("Tell me about this area"));
    }

    [Fact]
    public void What_fits_the_tour_counts_as_one_step_more_famous()
    {
        var guideBook = GuideBook with { AheadNow = null, Around = [Place("Castle", 2, 3, "national"), Place("Fort", 3, 3, "local") with { FitsTour = true }, Place("Museum", 1, 3, "local")] };

        Assert.Equal(["Castle", "Fort", "Museum", "Far Palace"], FactPicker.BestFirst(guideBook).Select(place => place.Name));
    }

    [Theory]
    [InlineData("What's that on my left?", "Left Mill")]
    [InlineData("And on the right side?", "Right Castle")]
    [InlineData("What's that ahead?", "Big Tower")]
    [InlineData("What's that at my two o'clock?", "Right Castle")]
    [InlineData("What's that at 9 o'clock?", "Left Mill")]
    [InlineData("What's right below us?", "Big Tower")]
    [InlineData("What are we flying over right now?", "Big Tower")]
    public void The_direction_in_the_question_comes_first(string question, string first)
    {
        Assert.Equal(first, Pick(question)[0]);
    }

    [Fact]
    public void Twelve_o_clock_is_between_eleven_and_one()
    {
        Assert.Equal(["Big Tower", "Far Palace"], Pick("What's at my twelve o'clock?")[..2]);
    }

    [Fact]
    public void The_place_of_the_last_answer_comes_before_everything_else()
    {
        Assert.Equal("Left Mill", Pick("Tell me more", "That's the Left Mill, near Right Castle. The Left Mill is old.")[0]);
    }

    [Fact]
    public void The_last_answer_may_be_about_a_place_that_is_not_in_the_guide_book_any_more()
    {
        Assert.Equal("Old Abbey", Pick("Tell me more", "That was the Old Abbey.", Place("Old Abbey", 1, 6))[0]);
    }

    [Fact]
    public void The_place_in_the_question_comes_before_the_last_answer_and_the_side()
    {
        Assert.Equal(["Right Castle", "Left Mill"], Pick("Is the Right Castle on my left?", "That's the Left Mill.")[..2]);
    }

    [Fact]
    public void A_name_inside_another_word_does_not_count()
    {
        Assert.Equal("Big Tower", Pick("Tell me more", "It goes deeper than that.", Place("Eper", 1, 6), Place("Deep", 1, 6))[0]);
    }

    [Fact]
    public void The_places_on_one_side_are_the_best_known_ones_closest_first()
    {
        var mills = Enumerable.Range(1, 6).Select(number => Place($"Mill {number}", number, clock: 9));
        var guideBook = GuideBook with { Around = [.. mills, Place("Left Castle", 7, clock: 10, fame: "famous"), Place("Right Castle", 1, clock: 3, fame: "famous")] };

        var onTheLeft = FactPicker.OnSide(guideBook, AskedSide.In("What's that on my left?")!);

        Assert.Equal(["Mill 1", "Mill 2", "Mill 3", "Mill 4", "Left Castle"], onTheLeft.Select(place => place.Name));
    }

    [Fact]
    public void A_place_without_an_article_can_be_on_the_side_too()
    {
        Assert.Contains("No Article", FactPicker.OnSide(GuideBook, AskedSide.In("What's that on my left?")!).Select(place => place.Name));
    }

    [Fact]
    public void Big_cities_in_the_distance_count_too()
    {
        var guideBook = GuideBook with { Cities = [new ListedPlace { Name = "Amsterdam", DistNm = 18, Clock = 10, Fame = "famous" }] };

        Assert.Contains("Amsterdam", FactPicker.BestFirst(guideBook).Select(place => place.Name));
    }
}
