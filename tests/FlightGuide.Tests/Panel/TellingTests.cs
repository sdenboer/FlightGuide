namespace FlightGuide.Tests.Panel;

/// <summary>The line on the card of what the guide is telling about (telling.js).</summary>
public class TellingTests
{
    [Theory]
    [InlineData("Sight", "ahead on the left", 2.43, "Ahead on the left · 2.4 nm")]
    [InlineData("Sight", "right below", 0, "Right below")]
    [InlineData("Past", "right", 24.6, "Story · 25 nm southwest")]
    [InlineData("Region", "right", 24.6, "About this area")]
    public void It_says_where_the_place_is(string kind, string side, double distanceNm, string expected)
    {
        var panel = new PanelScripts();
        panel.LoadFromPage("telling.js");

        Assert.Equal(expected, panel.Run(string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"return Telling.whereText({{kind: '{kind}', now: {{side: '{side}', dist_nm: {distanceNm}, compass: 'southwest'}}}});")));
    }
}
