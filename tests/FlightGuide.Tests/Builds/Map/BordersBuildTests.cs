using System.Net;
using FlightGuide.Builds;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Data;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Builds.Map;

public sealed class BordersBuildTests : IDisposable
{
    private const string Utrecht = """
        {"features":[{"properties":{"admin":"Netherlands","adm0_a3":"NLD","name":"Utrecht","type_en":"Province","wikidataid":"Q776"},"geometry":{"type":"Polygon","coordinates":[[[5,52],[6,52],[6,53],[5,52]]]}}]}
        """;

    /// <summary>A desert with a mountain range in it, and what is no landscape to tell about.</summary>
    private const string Landscapes = """
        {"features":[
         {"properties":{"FEATURECLA":"Desert","SCALERANK":1,"WIKIDATAID":"Q1"},"geometry":{"type":"Polygon","coordinates":[[[0,50],[20,50],[20,60],[0,60],[0,50]]]}},
         {"properties":{"FEATURECLA":"Range/mtn","SCALERANK":1,"WIKIDATAID":"Q2"},"geometry":{"type":"Polygon","coordinates":[[[5,52],[6,52],[6,53],[5,53],[5,52]]]}},
         {"properties":{"FEATURECLA":"Geoarea","SCALERANK":2,"WIKIDATAID":"Q3"},"geometry":{"type":"Polygon","coordinates":[[[4,51],[7,51],[7,54],[4,54],[4,51]]]}},
         {"properties":{"FEATURECLA":"Geoarea","SCALERANK":1,"WIKIDATAID":"Q4"},"geometry":{"type":"Polygon","coordinates":[[[4,51],[7,51],[7,54],[4,54],[4,51]]]}},
         {"properties":{"FEATURECLA":"Island","SCALERANK":3,"WIKIDATAID":"Q5"},"geometry":{"type":"Polygon","coordinates":[[[4,51],[7,51],[7,54],[4,54],[4,51]]]}},
         {"properties":{"FEATURECLA":"Plain","SCALERANK":3,"WIKIDATAID":null},"geometry":{"type":"Polygon","coordinates":[[[4,51],[7,51],[7,54],[4,54],[4,51]]]}}]}
        """;

    private static readonly Dictionary<string, string> NoCountries = [];
    private static readonly HashSet<string> NoneAbolished = [];

    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-borders-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private string Write(string name, string text)
    {
        var path = Path.Combine(folder, name);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void The_regions_file_gives_the_country_and_province_and_leaves_out_holes()
    {
        var geoJson = Write("in.geojson", """
            {"type":"FeatureCollection","features":[
             {"type":"Feature","properties":{"admin":"Netherlands","name_en":"Utrecht","type_en":"Province"},
              "geometry":{"type":"Polygon","coordinates":[
               [[5,52],[6,52],[6,53],[5,53],[5,52]],
               [[5.4,52.4],[5.6,52.4],[5.6,52.6],[5.4,52.6],[5.4,52.4]]]}},
             {"type":"Feature","properties":{"admin":"Belgium","name":"Elsewhere"},
              "geometry":{"type":"MultiPolygon","coordinates":[[[[10,50],[11,50],[11,51],[10,51],[10,50]]]]}},
             {"type":"Feature","properties":{"admin":"Nowhere"},"geometry":null}]}
            """);
        var output = Path.Combine(folder, "regions.json");

        var count = BordersBuild.Convert(geoJson, output, NoCountries, NoneAbolished, landscapes: []);
        var regions = new JsonRegionStore(output);

        Assert.Equal(2, count);
        Assert.Equal(("Netherlands", "Utrecht", "province"), (regions.WhereIs(52.2, 5.2).Country, regions.WhereIs(52.2, 5.2).Region, regions.WhereIs(52.2, 5.2).RegionType));
        Assert.True(regions.WhereIs(52.5, 5.5).IsOverTheSea);                    // in the hole
        Assert.Equal(("Belgium", "Elsewhere", "region"), (regions.WhereIs(50.5, 10.5).Country, regions.WhereIs(50.5, 10.5).Region, regions.WhereIs(50.5, 10.5).RegionType));
    }

    [Fact]
    public void A_region_without_a_proper_wikidata_number_has_none()
    {
        var geoJson = Write("in.geojson", """
            {"features":[{"properties":{"admin":"Netherlands","adm0_a3":"NLD","name":"Utrecht","wikidataid":""},"geometry":{"type":"Polygon","coordinates":[[[5,52],[6,52],[6,53],[5,52]]]}}]}
            """);
        var output = Path.Combine(folder, "regions.json");

        BordersBuild.Convert(geoJson, output, NoCountries, NoneAbolished, landscapes: []);

        Assert.Equal(new Locality("Netherlands", "Utrecht", "region"), new JsonRegionStore(output).WhereIs(52.3, 5.8));
    }

    [Fact]
    public void A_file_without_regions_is_refused_and_leaves_nothing_behind()
    {
        var geoJson = Write("in.geojson", """{"type":"FeatureCollection","features":[]}""");
        var output = Path.Combine(folder, "regions.json");

        Assert.Throws<InvalidOperationException>(() => BordersBuild.Convert(geoJson, output, NoCountries, NoneAbolished, landscapes: []));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public async Task A_new_download_replaces_the_borders_and_is_cleaned_up()
    {
        var output = Write("regions.json", "[]");
        using var http = Server(Utrecht);

        await Build(http, output).RunAsync(CancellationToken.None);

        Assert.Equal(new Locality("Netherlands", "Utrecht", "province", Wikidata: "Q776", CountryWikidata: "Q55"), new JsonRegionStore(output).WhereIs(52.3, 5.8));
        Assert.Equal([output], Directory.GetFiles(folder));
    }

    [Fact]
    public async Task Landscapes_come_along_the_smallest_first_and_without_half_continents_and_islands()
    {
        var output = Path.Combine(folder, "regions.json");
        using var http = Server(Utrecht);

        await Build(http, output).RunAsync(CancellationToken.None);
        var regions = new JsonRegionStore(output);

        Assert.Equal(["Q2", "Q3", "Q1"], regions.LandscapesAt(52.3, 5.8));
        Assert.Equal(["Q1"], regions.LandscapesAt(58, 5.8));
        Assert.Equal("Utrecht", regions.WhereIs(52.3, 5.8).Region);
        Assert.True(regions.WhereIs(58, 5.8).IsOverTheSea);                      // a landscape is no country
    }

    [Fact]
    public async Task Wikidata_says_which_regions_are_abolished()
    {
        var output = Path.Combine(folder, "regions.json");
        using var http = Server(Utrecht, abolished: "Q776");

        await Build(http, output).RunAsync(CancellationToken.None);

        Assert.True(new JsonRegionStore(output).WhereIs(52.3, 5.8).IsAbolished);
    }

    [Fact]
    public async Task Without_an_answer_of_wikidata_the_old_borders_stay()
    {
        var output = Write("regions.json", "old");
        using var http = Server(Utrecht, wikidataStatus: HttpStatusCode.BadRequest);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Build(http, output).RunAsync(CancellationToken.None));

        Assert.Equal("old", File.ReadAllText(output));
    }

    [Theory]
    [InlineData("<html>")]
    [InlineData("""{"features":[]}""")]
    public async Task A_download_that_is_no_borders_file_leaves_the_old_borders_alone(string download)
    {
        var output = Write("regions.json", "old");
        using var http = Server(download);

        await Assert.ThrowsAnyAsync<Exception>(() => Build(http, output).RunAsync(CancellationToken.None));

        Assert.Equal("old", File.ReadAllText(output));
    }

    private BordersBuild Build(HttpClient http, string output) =>
        new(http, new WikidataClient(http, (_, _) => Task.CompletedTask), Path.Combine(folder, "download"), output, _ => { });

    /// <summary>Gives these provinces, the countries file with the Netherlands in it, and Wikidata's answer with the abolished one.</summary>
    private static HttpClient Server(string provinces, string? abolished = null, HttpStatusCode wikidataStatus = HttpStatusCode.OK) =>
        new(new FakeHttpHandler((request, _) => request.RequestUri!.ToString() switch
        {
            BordersBuild.Url => Answer(provinces),
            BordersBuild.CountriesUrl => Answer("""{"features":[{"properties":{"ADM0_A3":"NLD","WIKIDATAID":"Q55"}}]}"""),
            BordersBuild.LandscapesUrl => Answer(Landscapes),
            _ => Answer(WikidataAnswer(abolished), wikidataStatus),
        }));

    private static HttpResponseMessage Answer(string text, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(text) };

    private static string WikidataAnswer(string? number)
    {
        var row = number is null ? "" : $$$"""{"region":{"value":"http://www.wikidata.org/entity/{{{number}}}"}}""";
        return $$$"""{"results":{"bindings":[{{{row}}}]}}""";
    }
}
