using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Tests.Conversation;

/// <summary>The places a question names.</summary>
public class NamedPlacesTests
{
    private static readonly string[] Around =
    [
        "Utrecht", "Domkerk", "Dom Tower of Utrecht", "Kasteel de Haar", "Château de Chambord", "Battle of Zutphen", "Laren, North Holland",
        "Apeldoorn", "Akureyrarkirkja", "Best", "Tiel", "Breda", "Houten", "Rietveld Schröder House", "Traiectum (Utrecht)",
    ];

    private static string[] Named(string question) =>
        [.. NamedPlaces.In(question, Around.Select(name => new ListedPlace { Name = name })).Select(place => place.Name)];

    [Theory]
    [InlineData("Can you tell me something more about this Dom Tower?", "Dom Tower of Utrecht")]
    [InlineData("What about the dom tower of utrecht?", "Dom Tower of Utrecht")]
    [InlineData("Is that the castle de Haar?", "Kasteel de Haar")]
    [InlineData("Where is Chambord?", "Château de Chambord")]
    [InlineData("Tell me about Chateau de Chambord", "Château de Chambord")]
    [InlineData("What do you know about the Rietveld Schroder house?", "Rietveld Schröder House")]
    [InlineData("Tell me about Laren.", "Laren, North Holland")]
    [InlineData("What happened in Zutphen, the Battle of Zutphen?", "Battle of Zutphen")]
    [InlineData("Tell me about Aepoldorn.", "Apeldoorn")]
    [InlineData("Who lives in Best?", "Best")]
    public void The_place_in_the_question_is_found(string question, string name)
    {
        Assert.Equal(name, Named(question)[0]);
    }

    [Fact]
    public void The_longest_name_comes_first()
    {
        Assert.Equal(["Dom Tower of Utrecht", "Utrecht"], Named("Is the Dom Tower the oldest in Utrecht?")[..2]);
    }

    [Theory]
    [InlineData("Tell me more")]
    [InlineData("Thanks. Tell me a joke about this area.")]
    [InlineData("What's the best story about that castle?")]
    [InlineData("What's that church, or that tower by the river?")]
    [InlineData("Was there a battle here?")]
    [InlineData("Where do they bake bread?")]
    public void Other_questions_name_no_place(string question)
    {
        Assert.Empty(Named(question));
    }
}
