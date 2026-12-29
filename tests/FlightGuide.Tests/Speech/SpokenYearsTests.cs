using FlightGuide.Speech;

namespace FlightGuide.Tests.Speech;

/// <summary>The two numbers of a year, joined so that Kokoro says them without a gap.</summary>
public class SpokenYearsTests
{
    [Theory]
    [InlineData("Back in fourteen eighty-two, it burned.", "Back in fourteen-eighty-two, it burned.")]
    [InlineData("Nineteen forty was a hard year.", "Nineteen-forty was a hard year.")]
    [InlineData("It closed in twenty twenty-six.", "It closed in twenty-twenty-six.")]
    [InlineData("On the house, and after 1674, they were used to it.", "On the house, and after sixteen-seventy-four, they were used to it.")]
    [InlineData("Built between 1321 and 1382.", "Built between thirteen-twenty-one and thirteen-eighty-two.")]
    [InlineData("In 1940 it closed, until 2026.", "In nineteen-forty it closed, until twenty-twenty-six.")]
    public void The_two_numbers_of_a_year_are_joined(string written, string spoken)
    {
        Assert.Equal(spoken, SpokenYears.Join(written));
    }

    [Theory]
    [InlineData("About fifty minutes, or twenty-five miles.")]
    [InlineData("In six hundred and ninety-five.")]
    [InlineData("Ten people, twenty boats.")]
    [InlineData("In 1702, 1516, 1900, 2005 and the 1970s.")]
    [InlineData("About 1,674 people, 16745 trees and 1674.5 metres.")]
    public void Other_numbers_stay_as_they_are(string sentence)
    {
        Assert.Equal(sentence, SpokenYears.Join(sentence));
    }
}
