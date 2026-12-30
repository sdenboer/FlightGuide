using System.Globalization;

namespace FlightGuide.Tests.Panel;

/// <summary>The places of the guide book as the page keeps them (places.js).</summary>
public class PlacesTests
{
    [Fact]
    public void A_place_of_any_list_can_fit_your_tour_and_a_place_without_a_spot_on_the_map_is_left_out()
    {
        Assert.Equal("Castle: true, Church: false", new PanelScripts().Run("""
            const marker = name => ({list: 'around', name: name, lat: 52, lon: 5});
            const shown = (name, fitsTour) => ({key: 'around|' + name, marker: marker(name), fits_tour: fitsTour});
            const status = {
                map: {places: [marker('Castle'), marker('Church')]},
                voice_chat: {voice: {telling: null}},
                groups: [{title: 'Around you', places: [shown('Castle', true), shown('Church', false), shown('Too new', true)]}],
            };
            return placesOf(status).map(place => place.name + ': ' + place.fitsTour).join(', ');
            """));
    }

    [Theory]
    [InlineData("2.6 nm · 1 o'clock", 2.7, "2.7 nm · 1 o'clock")]
    [InlineData("38 nm · 318° · 25 min", 38.5, "39 nm · 318° · 25 min")]
    [InlineData("3 min ago", 2.7, "3 min ago")]
    public void The_place_being_told_about_is_as_far_away_in_the_list_as_on_its_card(string inTheList, double onTheCard, string expected)
    {
        Assert.Equal($"{expected}, {inTheList}", new PanelScripts().Run($$$"""
            const marker = name => ({list: 'ahead_course', name: name, lat: 52, lon: 5, wikipedia_link: 'https://en.wikipedia.org/wiki/' + name});
            const shown = name => ({key: 'ahead_course|' + name, marker: marker(name), where: "{{{inTheList}}}"});
            const telling = {place: marker('Castle'), now: {dist_nm: {{{onTheCard.ToString(CultureInfo.InvariantCulture)}}} }};
            const status = {
                map: {places: [marker('Castle'), marker('Church')]},
                voice_chat: {voice: {telling: telling}},
                groups: [{title: 'On your course', places: [shown('Castle'), shown('Church')]}],
            };
            return placesOf(status).map(place => place.where).join(', ');
            """));
    }
}
