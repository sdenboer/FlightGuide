using Jint;

namespace FlightGuide.Tests.Web;

/// <summary>The script of the map on the Flight page, with an imitation of Leaflet that remembers the tooltips.</summary>
public class FlightMapTests
{
    private const string AroundTheScript = """
        const window = {}, tooltips = [];
        const document = {createElement: () => ({})};
        class ResizeObserver { observe() { } }
        const special = {getZoom: () => 11, bindTooltip: tooltip => { tooltips.push(tooltip); return leaflet; }};
        const leaflet = new Proxy(() => { }, {get: (_, name) => special[name] || leaflet, set: () => true, apply: () => leaflet});
        const L = leaflet;
        """;

    [Fact]
    public void A_place_name_with_html_in_it_is_shown_as_text()
    {
        var engine = new Engine();
        engine.Execute(AroundTheScript);
        engine.Execute(File.ReadAllText(TestFiles.Source("FlightGuide", "Web", "Pages", "flight-map.js")));

        engine.Execute("""
            window.FlightMap.create({}, {});
            const place = {id: 'a', name: '<img src=x onerror=alert(1)>', lat: 52, lon: 5, list: 'around', filter: 'towns'};
            window.FlightMap.update({lat: 52, lon: 5, heading: 0, places: [place], flightPlan: []}, null, false, false);
            """);

        Assert.Equal("""[{"textContent":"<img src=x onerror=alert(1)>"}]""", engine.Evaluate("JSON.stringify(tooltips)").AsString());
    }
}
