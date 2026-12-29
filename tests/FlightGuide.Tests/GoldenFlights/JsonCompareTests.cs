using System.Text.Json.Nodes;

namespace FlightGuide.Tests.GoldenFlights;

/// <summary>The golden comparison must notice real differences, or a passing golden test means nothing.</summary>
public class JsonCompareTests
{
    private static List<string> Compare(string expected, string actual) =>
        JsonCompare.Differences(JsonNode.Parse(expected), JsonNode.Parse(actual));

    [Fact]
    public void Equal_values_have_no_differences()
    {
        Assert.Empty(Compare("""{"a": [1, "x", null], "b": {"c": true}}""", """{"b": {"c": true}, "a": [1, "x", null]}"""));
    }

    [Fact]
    public void A_number_may_differ_in_the_last_digit_only()
    {
        Assert.Empty(Compare("""{"dist_nm": 1.2}""", """{"dist_nm": 1.205}"""));
        Assert.Single(Compare("""{"dist_nm": 1.2}""", """{"dist_nm": 1.3}"""));
    }

    [Fact]
    public void Text_missing_and_extra_fields_are_differences()
    {
        Assert.Single(Compare("""{"name": "Dom"}""", """{"name": "Dam"}"""));
        Assert.Single(Compare("""{"name": "Dom"}""", "{}"));
        Assert.Single(Compare("{}", """{"name": "Dom"}"""));
    }

    [Fact]
    public void Lists_must_have_the_same_items_in_the_same_order()
    {
        Assert.Single(Compare("""["a", "b"]""", """["a"]"""));
        Assert.Equal(2, Compare("""["a", "b"]""", """["b", "a"]""").Count);
    }
}
