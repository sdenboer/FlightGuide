using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Tests.Fakes;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Web;

/// <summary>The W behind a place's name on the page opens its Wikipedia article.</summary>
public class WikipediaLinkTests
{
    private const string DeHaarLink = "https://en.wikipedia.org/wiki/De_Haar_Castle";

    private readonly TestGuide test = new();

    [Theory]
    [InlineData("en", "De Haar Castle", DeHaarLink)]
    [InlineData("nl", "Kasteel Ruïne?", "https://nl.wikipedia.org/wiki/Kasteel_Ru%C3%AFne%3F")]
    [InlineData("de", "Obervieland#Arsten", "https://de.wikipedia.org/wiki/Obervieland#Arsten")]
    public void An_article_links_to_its_page_in_its_language(string language, string title, string link) =>
        Assert.Equal(link, new ArticleTitle(language, title).Link);

    [Theory]
    [InlineData("en", "De Haar Castle")]
    [InlineData("nl", "Kasteel Ruïne?")]
    [InlineData("de", "Obervieland#Arsten")]
    public void The_link_leads_back_to_the_article(string language, string title)
    {
        var article = new ArticleTitle(language, title);

        Assert.Equal(article, ArticleTitle.FromLink(article.Link));
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://example.com/wiki/Utrecht")]
    [InlineData("https://example.com/https://en.wikipedia.org/wiki/Utrecht")]
    public void Another_address_is_no_article(string link) => Assert.Null(ArticleTitle.FromLink(link));

    [Theory]
    [InlineData("nl:Kasteel de Haar", "nl", "Kasteel de Haar")]
    [InlineData("zh-min-nan:Utrecht", "zh-min-nan", "Utrecht")]
    public void The_map_s_tag_names_the_language_and_the_title(string tag, string language, string title) =>
        Assert.Equal(new ArticleTitle(language, title), ArticleTitle.FromMapTag(tag));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Kasteel de Haar")]
    [InlineData("https://nl.wikipedia.org/wiki/Kasteel_de_Haar")]
    public void A_tag_without_a_language_is_no_article(string? tag) => Assert.Null(ArticleTitle.FromMapTag(tag));

    [Fact]
    public void The_store_reads_the_article_of_a_map_place()
    {
        using var data = new TempData();
        data.MakeMap(("c", "Kasteel de Haar", "historic castle", [Point(1, 60)], null), ("m", "Old Mill", "man_made windmill", [Point(1, 90)], null));
        data.TagWithArticle("c", "en:De Haar Castle");

        var places = data.Store.MapPlacesIn(EarthMath.BoxAround([Start], 20), filterIds: null);

        Assert.Equal(DeHaarLink, places.Single(place => place.Id == "c").WikipediaLink);
        Assert.Null(places.Single(place => place.Id == "m").WikipediaLink);
    }

    [Fact]
    public void A_place_in_the_guide_book_links_to_the_article_that_is_found_and_else_to_the_one_the_map_names()
    {
        var found = Castle("c1", "Kasteel de Haar", Point(1, 60)) with { Wikidata = "Q1", MapArticle = new ArticleTitle("nl", "Kasteel de Haar") };
        var named = Castle("c2", "Slot Zuylen", Point(1.5, 300)) with { MapArticle = new ArticleTitle("nl", "Slot Zuylen") };
        var unknown = Castle("c3", "Lone Castle", Point(1.2, 120));
        test.Places.Add(found, named, unknown, WikipediaPlace("a1", "De Haar Castle", "Wikipedia landmark", Point(1, 60)) with { Wikidata = "Q1" });

        test.Fly(Sample(Start, track: 0));

        Assert.Equal(DeHaarLink, LinkOf("c1"));
        Assert.Equal("https://nl.wikipedia.org/wiki/Slot_Zuylen", LinkOf("c2"));
        Assert.Null(LinkOf("c3"));
    }

    [Fact]
    public void A_pick_keeps_its_link_when_no_lookup_finds_it()
    {
        var editor = new SettingsEditor(test.Settings, new FakeSecretStore(), FakeModelCatalog.NoChoices);
        editor.SetPicked(new PickedPlace("far", "De Haar Castle", "historic castle", "castles", 1, 2, Wikipedia: true, WikipediaLink: DeHaarLink), pick: true);

        test.Fly(Sample(Start, track: 0));

        Assert.Equal(DeHaarLink, LinkOf("far"));
    }

    private string? LinkOf(string id)
    {
        test.Guide.CurrentGuideBook();                                           // the map is drawn with the guide book
        return test.Guide.CurrentMap().Places.Single(marker => marker.Id == id).WikipediaLink;
    }

    private static Place Castle(string id, string name, LatLon at) =>
        new(id, name, "historic castle", PlaceSource.Map, "castles", [at], HasWikipediaArticle: true);
}
