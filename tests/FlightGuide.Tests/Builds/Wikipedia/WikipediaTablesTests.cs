using FlightGuide.Builds.Wikipedia;

namespace FlightGuide.Tests.Builds.Wikipedia;

public class WikipediaTablesTests
{
    private static InsertStatement Statement(string[] columns, string values) => new(columns, values);

    [Fact]
    public void Locations_are_the_primary_ones_on_earth_with_a_lower_case_type()
    {
        var statement = Statement(
            ["gt_id", "gt_page_id", "gt_globe", "gt_primary", "gt_lat", "gt_lon", "gt_type"],
            "(1,10,'earth',1,52.1,5.2,'Landmark'),(2,11,'moon',1,1,1,''),(3,12,'earth',0,1,1,'city')");

        var found = WikipediaTables.Locations(statement);

        Assert.Equal([(10, 52.1, 5.2, "landmark")], found);
    }

    [Fact]
    public void Titles_are_the_wanted_articles_without_redirects_and_other_pages()
    {
        var statement = Statement(
            ["page_id", "page_namespace", "page_title", "page_is_redirect", "page_len"],
            "(1,0,'Utrecht_(city)',0,500),(2,0,'Redirect_page',1,10),(3,1,'Talk',0,5),(4,0,'Not_wanted',0,9)");

        var found = WikipediaTables.Titles(statement, new HashSet<int> { 1, 2, 3 });

        Assert.Equal(("Utrecht (city)", 500), found.Single().Value);
        Assert.Equal(1, found.Single().Key);
    }

    [Fact]
    public void A_table_with_another_layout_is_refused()
    {
        var statement = Statement(["title", "page_id"], "('A',1)");

        Assert.Throws<InvalidOperationException>(() => WikipediaTables.Titles(statement, new HashSet<int> { 1 }));
    }

    [Fact]
    public void Wikidata_numbers_and_short_descriptions_come_from_their_own_properties()
    {
        var statement = Statement(
            ["pp_page", "pp_propname", "pp_value", "pp_sortkey"],
            "(1,'wikibase_item','Q9920',NULL),(1,'wikibase-shortdesc','Dutch city',NULL),(1,'page_image','x.jpg',NULL),(2,'wikibase_item','Q1',NULL)");

        var found = WikipediaTables.PageProperties(statement, new HashSet<int> { 1 });

        Assert.Equal(("Q9920", "Dutch city"), found.Single().Value);
    }

    [Fact]
    public void A_page_with_only_a_number_has_no_description()
    {
        var statement = Statement(["pp_page", "pp_propname", "pp_value", "pp_sortkey"], "(1,'wikibase_item','Q9920',NULL)");

        var found = WikipediaTables.PageProperties(statement, new HashSet<int> { 1 });

        Assert.Equal(("Q9920", null), found.Single().Value);
    }

    [Fact]
    public void Other_languages_are_counted_per_page_and_give_the_title_in_the_wanted_language()
    {
        var statement = Statement(["ll_from", "ll_lang", "ll_title"], "(1,'de','Hafen'),(1,'en','Port_of_Rotterdam'),(1,'fr','Port'),(2,'en','X')");

        var found = WikipediaTables.OtherLanguages(statement, new HashSet<int> { 1 }, "en");

        Assert.Equal((3, "Port of Rotterdam"), found.Single().Value);
    }

    [Fact]
    public void A_page_without_a_title_in_the_wanted_language_has_none()
    {
        var statement = Statement(["ll_from", "ll_lang", "ll_title"], "(1,'de','Hafen'),(1,'en','')");

        var found = WikipediaTables.OtherLanguages(statement, new HashSet<int> { 1 }, "en");

        Assert.Equal((2, null), found.Single().Value);
    }
}
