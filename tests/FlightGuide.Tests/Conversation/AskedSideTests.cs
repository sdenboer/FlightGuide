using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Tests.Conversation;

/// <summary>Which side of the plane a question names.</summary>
public class AskedSideTests
{
    [Theory]
    [InlineData("What's that on my left?", "ahead on the left, left, behind on the left")]
    [InlineData("what's that on the left there", "ahead on the left, left, behind on the left")]
    [InlineData("And the left-hand side?", "ahead on the left, left, behind on the left")]
    [InlineData("What do I see out of the right window?", "ahead on the right, right, behind on the right")]
    [InlineData("What's that off the right wing?", "ahead on the right, right, behind on the right")]
    [InlineData("What's to the right of us?", "ahead on the right, right, behind on the right")]
    [InlineData("What's behind us?", "behind on the right, behind, behind on the left")]
    [InlineData("What's that behind?", "behind on the right, behind, behind on the left")]
    [InlineData("What's straight ahead?", "ahead")]
    [InlineData("What's that just off the nose?", "ahead")]
    [InlineData("What's that ahead?", "ahead, ahead on the right, ahead on the left")]
    [InlineData("What's in front of us?", "ahead, ahead on the right, ahead on the left")]
    [InlineData("What's that ahead on the left?", "ahead on the left")]
    [InlineData("What's that on the left behind us?", "behind on the left")]
    [InlineData("What's at my two o'clock?", "ahead on the right, right")]
    [InlineData("What's at my 12 o'clock?", "ahead, ahead on the right, ahead on the left")]
    public void A_question_about_a_side_gets_the_places_there(string question, string sides)
    {
        Assert.Equal(sides.Split(", ").Order(), SidesFoundBy(question).Order());
    }

    [Theory]
    [InlineData("What's left of the castle?")]
    [InlineData("What's that to the left of the river?")]
    [InlineData("What's on the right side of the river?")]
    [InlineData("How much of the old town is left?")]
    [InlineData("We left Utrecht, didn't we?")]
    [InlineData("What are we flying over right now?")]
    [InlineData("Is that right?")]
    [InlineData("Are we on the right track?")]
    [InlineData("Who lives on the left bank?")]
    [InlineData("What's right below us?")]
    [InlineData("Go ahead and tell me")]
    [InlineData("What's in front of the church?")]
    [InlineData("What's the story behind that castle?")]
    [InlineData("Is it on my left or on my right?")]
    [InlineData("Tell me about this area")]
    public void Other_questions_have_no_side(string question)
    {
        Assert.Null(AskedSide.In(question));
    }

    [Fact]
    public void What_is_right_below_is_on_no_side()
    {
        var below = new ListedPlace { Name = "Below", Clock = 9, Side = Sides.RightBelow };

        Assert.False(AskedSide.In("What's that on my left?")!.Has(below));
        Assert.False(AskedSide.In("What's at my nine o'clock?")!.Has(below));
    }

    /// <summary>One place on every clock position, and the sides of the ones that are found.</summary>
    private static IEnumerable<string> SidesFoundBy(string question)
    {
        var asked = AskedSide.In(question)!;
        return Enumerable.Range(1, 12)
            .Select(hour => new ListedPlace { Name = $"At {hour}", Clock = hour, Side = Sides.Of(hour * 30) })
            .Where(asked.Has)
            .Select(place => place.Side!)
            .Distinct();
    }
}
