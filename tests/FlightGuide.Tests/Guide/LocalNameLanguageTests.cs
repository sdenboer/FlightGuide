using FlightGuide.Core.Domain.Places;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>Local names are said in the language of the country or province below.</summary>
public class LocalNameLanguageTests
{
    private readonly TestGuide test = new();

    private string? LanguageOf(string country, string name, params Place[] places)
    {
        test.Regions.Answer = new Locality(country, null, null);
        test.Places.Add(places);
        test.Fly(Sample(Start, track: 0.0));
        test.Guide.RunLookup(LookupKind.Borders);
        return test.Guide.LocalNames().FirstOrDefault(local => local.Name == name && local.Language is not null)?.Language;
    }

    private static Place GermanArticle() =>
        WikipediaPlace("a", "Radium Lake", "Wikipedia waterbody", Point(2, 90), score: 60000) with { Language = "de" };

    [Theory]
    [InlineData("Canada", "Quebec", "fr")]
    [InlineData("Canada", "British Columbia", null)]
    [InlineData("Belgium", "East Flanders", "nl")]
    [InlineData("Belgium", "Namur", "fr")]
    [InlineData("Belgium", "Brussels Capital", null)]
    [InlineData("Switzerland", "Lucerne", "de")]
    [InlineData("Switzerland", "Bern", null)]
    public void A_province_or_canton_can_have_its_own_language(string country, string region, string? language)
    {
        Assert.Equal(language, Languages.Of(new Locality(country, region, null)));
    }

    [Fact]
    public void In_canada_a_map_name_gets_no_language_whatever_articles_are_nearby()
    {
        Assert.Null(LanguageOf("Canada", "Harrison Lake", MapPlace("m", "Harrison Lake", "natural water", Point(1, 0)), GermanArticle()));
    }

    [Fact]
    public void In_the_netherlands_a_map_name_is_dutch()
    {
        Assert.Equal("nl", LanguageOf("Netherlands", "Lek", MapPlace("m", "Lek", "waterway river", Point(1, 0))));
    }

    [Fact]
    public void An_english_article_in_the_netherlands_is_dutch()
    {
        var article = WikipediaPlace("f", "Flevoland", "Wikipedia landmark", Point(2, 90), score: 60000) with { Language = "en" };

        Assert.Equal("nl", LanguageOf("Netherlands", "Flevoland", article));
    }

    [Fact]
    public void A_village_near_the_place_told_about_counts_though_it_is_far_from_the_plane()
    {
        test.Regions.Answer = new Locality("Netherlands", null, null);
        test.Places.Add(MapPlace("v", "Camperduin", "place hamlet", Point(31, 270)));
        test.Fly(Sample(Start, track: 0.0));
        test.Guide.RunLookup(LookupKind.Borders);
        var spot = Point(30, 270);
        var wreck = new ListedPlace { Name = "Wreck", Marker = new MapMarker("Wreck", "event", MarkerLists.Explore, null, true, spot.Latitude, spot.Longitude) };

        Assert.DoesNotContain(test.Guide.LocalNames(), local => local.Name == "Camperduin");
        Assert.Contains(new LocalName("Camperduin", "nl"), test.Guide.LocalNames([wreck]));
    }

    [Fact]
    public void A_german_article_in_italy_gets_no_language()
    {
        Assert.Null(LanguageOf("Italy", "Radium Lake", GermanArticle()));
    }
}
