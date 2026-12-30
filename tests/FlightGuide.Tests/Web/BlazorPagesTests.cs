using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Web.Pages;

namespace FlightGuide.Tests.Web;

/// <summary>The texts on the pages.</summary>
public class BlazorPagesTests
{
    private static readonly FlightMap Plane = new() { Lat = 52, Lon = 5, MagVar = 2, SpeedKt = 120 };

    [Fact]
    public void The_way_there_is_the_distance_the_magnetic_heading_and_the_minutes()
    {
        Assert.Equal("6 nm, 358°, 3 min", WayThere.Text(Plane, 52.1, 5));
    }

    [Fact]
    public void Without_the_magnetic_variation_the_heading_is_true()
    {
        Assert.Equal("6 nm, 360°T, 3 min", WayThere.Text(Plane with { MagVar = null }, 52.1, 5));
    }

    [Fact]
    public void A_parked_plane_has_no_minutes()
    {
        Assert.Equal("6 nm, 358°", WayThere.Text(Plane with { SpeedKt = 0 }, 52.1, 5));
    }

    [Fact]
    public void Without_a_plane_there_is_no_way_there()
    {
        Assert.Equal("", WayThere.Text(FlightMap.Empty, 52.1, 5));
    }

    [Theory]
    [InlineData("historic castle", "Castle")]
    [InlineData("Wikipedia railwaystation", "Railway station")]
    [InlineData("historic castle;ruins", "Castle")]
    [InlineData("Wikipedia article", "No description")]
    [InlineData("building yes", "No description")]
    [InlineData("", "No description")]
    [InlineData(null, "No description")]
    public void A_place_without_a_description_says_what_kind_it_is(string? type, string expected)
    {
        Assert.Equal(expected, PlaceKindName.Of(type));
    }

    [Fact]
    public void Only_lists_with_places_get_a_heading()
    {
        var guideBook = GuideBookWith(ahead: [new ListedPlace { Name = "Dom Tower", Type = "historic tower", DistNm = 2.1, EtaMin = 1 }]);
        var marker = new MapMarker("Dom Tower", "historic tower", "ahead_now", "churches", Wikipedia: true, 52.09, 5.12);

        var group = Assert.Single(PlaceGroups.Of(guideBook, Plane with { Places = [marker] }));

        Assert.Equal("Ahead", group.Title);
        var place = Assert.Single(group.Places);
        Assert.Equal(("2.1 nm, 1 min", "Tower", marker), (place.Where, place.About, place.Marker));
    }

    [Theory]
    [InlineData(0.2, "2.1 nm · 1 min")]
    [InlineData(2.5, "2.1 nm · 3 min")]
    public void The_toolbar_panel_has_whole_minutes_and_its_own_words(double minutes, string expected)
    {
        var guideBook = GuideBookWith(ahead: [new ListedPlace { Name = "Dom Tower", DistNm = 2.1, EtaMin = minutes }]);

        var group = Assert.Single(PlaceGroups.Of(guideBook, Plane, ListWording.ToolbarPanel));

        Assert.Equal(("Ahead now", expected), (group.Title, group.Places[0].Where));
        Assert.Equal("6.0 nm · 358° · 3 min", WayThere.Text(Plane, 52.1, 5, ListWording.ToolbarPanel));
    }

    [Fact]
    public void A_place_that_is_not_on_the_map_is_still_in_the_list()
    {
        var guideBook = GuideBookWith(ahead: [new ListedPlace { Name = "Somewhere" }]);

        Assert.Equal("Somewhere", Assert.Single(PlaceGroups.Of(guideBook, FlightMap.Empty)[0].Places).Marker.Name);
    }

    [Fact]
    public void In_every_list_but_your_picks_it_is_known_which_places_fit_the_tour()
    {
        ListedPlace[] listed = [new() { Name = "Castle", FitsTour = true }, new() { Name = "Church" }];
        var guideBook = GuideBookWith(listed) with { AheadCourse = listed, Around = listed, Passed = listed };
        FarSight Sight(string name, bool fits) => new(name, "", null, 9, 3, "east", InGuideBook: false, 52, 5, Tour: fits);
        var map = Plane with
        {
            Picks = [new MapPick("id", "Pick", "", null, false, 9, 3, "east", 52, 5)],
            Recommendations = [Sight("Castle", fits: true), Sight("Church", fits: false)],
        };

        var groups = PlaceGroups.Of(guideBook, map, ListWording.ToolbarPanel);

        Assert.Equal([false], groups[0].Places.Select(place => place.FitsTour));
        Assert.Equal(6, groups.Count);
        Assert.All(groups.Skip(1), group => Assert.Equal([true, false], group.Places.Select(place => place.FitsTour)));
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(1_500, "2 KB")]
    [InlineData(512_000_000, "512 MB")]
    [InlineData(6_340_000_000, "6.3 GB")]
    public void File_sizes_are_easy_to_read(long bytes, string expected)
    {
        Assert.Equal(expected, FileSize.Text(bytes));
    }

    [Theory]
    [InlineData(true, GuidePhase.Ready, null, false, "Push to talk")]
    [InlineData(true, GuidePhase.Ready, null, true, "Muted")]
    [InlineData(true, GuidePhase.Ready, "AI refuses your key", true, "AI refuses your key")]
    [InlineData(true, GuidePhase.Loading, null, false, "Loading…")]
    [InlineData(false, GuidePhase.Off, null, false, "Push to talk")]
    public void The_talk_line_says_whether_you_can_talk(bool isApiMode, GuidePhase phase, string? problem, bool isQuiet, string expected)
    {
        Assert.Equal(expected, TalkLine.Of(new PushToTalkState("Headset", Live: false, "F12", Problem: null, Listening: false), isApiMode, Guide(phase, problem, isQuiet)));
    }

    [Theory]
    [InlineData(GuidePhase.Ready, null, false, "Ready")]
    [InlineData(GuidePhase.Ready, null, true, "Muted")]
    [InlineData(GuidePhase.Ready, "Something went wrong", false, "Something went wrong")]
    [InlineData(GuidePhase.Loading, null, false, "Loading…")]
    public void Without_ai_the_line_says_how_the_guide_is(GuidePhase phase, string? problem, bool isQuiet, string expected)
    {
        Assert.Equal(expected, TalkLine.WithoutAi(Guide(phase, problem, isQuiet)));
    }

    [Fact]
    public void Every_look_of_a_marker_is_a_picture()
    {
        foreach (var look in new[] { "badge", "pin", "dot" })
        {
            Assert.StartsWith("<svg", MarkerIcons.Svg(look, "castles"));
        }

        Assert.NotEqual(MarkerIcons.Svg("badge", "castles"), MarkerIcons.Svg("badge", "not in the list"));
    }

    private static VoiceChatState Guide(GuidePhase phase, string? problem, bool isQuiet) => new(
        StatusOf(phase), problem, [],
        new VoiceState(Ready: true, Problem: null, WhisperOn: null, IsTalking: false, Reading: null, Telling: null, isQuiet));

    private static GuideStatus StatusOf(GuidePhase phase) =>
        phase switch { GuidePhase.Ready => GuideStatus.Ready, GuidePhase.Loading => GuideStatus.Loading, _ => GuideStatus.Off };

    private static GuideBook GuideBookWith(IReadOnlyList<ListedPlace> ahead) => new() { Status = GuideBook.OkStatus, Updated = "", AheadNow = ahead };
}
