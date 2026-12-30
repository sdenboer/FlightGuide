using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using static FlightGuide.Tests.TestGuide;

namespace FlightGuide.Tests.Guide;

/// <summary>Fly north at 120 kt for 4 minutes, nose crabbed 5 degrees right, past some known places.</summary>
public class PlaceListsTests
{
    private readonly Dictionary<int, GuideBook> guideBookAtSecond = [];
    private readonly TestGuide test = new();

    public PlaceListsTests()
    {
        var river = new[] { -3, -2, -1, 0, 1, 2, 3 }.Select(x => EarthMath.Project(Point(4, 0), 90, x)).ToArray();
        test.Places.Add(
            MapPlace("a", "Lone Peak", "natural peak", Point(1.0, 60)),
            WikipediaPlace("e", "Lone Peak (Utah)", "Wikipedia landmark", Point(1.0, 60)),      // same place, Wikipedia title
            MapPlace("b", "Big River", "waterway river", river),
            WikipediaPlace("c", "Far Town", "Wikipedia article", Point(12, 2)),
            MapPlace("d", "Old Mine", "historic mine", Point(0.3, 270)));
        test.Places.Peaks.Add(new MapPeak("Big One", Point(30, 5), "11000 ft", HasWikipediaArticle: true));
        test.Places.Peaks.Add(new MapPeak("Behind", Point(20, 180), "10500 ft", HasWikipediaArticle: false));

        var position = Start;
        for (var second = 0; second < 240; second++)
        {
            test.Guide.Update(Sample(position, track: 0.0, heading: 5.0));
            if (second == 0)
            {
                test.LookAround();
            }

            var guideBook = test.Guide.CurrentGuideBook();           // the real app writes the guide book every second
            if (second is 0 or 90 or 239)
            {
                guideBookAtSecond[second] = guideBook;
            }

            position = EarthMath.Project(position, 0, 120.0 / 3600);
            test.Clock.Advance(1);
        }
    }

    [Fact]
    public void Around_with_clock_positions()
    {
        Assert.Equal(["Old Mine", "Lone Peak"], test.Names(guideBookAtSecond[0].Around));
        Assert.Equal(2, guideBookAtSecond[0].Around![1].Clock);          // 60 degrees, nose 5 degrees right
    }

    [Fact]
    public void Duplicate_names_are_shown_once_with_the_article_flag()
    {
        var lonePeak = guideBookAtSecond[0].Around![1];

        Assert.Equal("natural peak", lonePeak.Type);
        Assert.True(lonePeak.Wikipedia);
    }

    [Fact]
    public void Ahead_on_the_track_and_on_the_course()
    {
        Assert.Equal(["Big River", "Far Town"], test.Names(guideBookAtSecond[0].AheadCourse));
        var river = guideBookAtSecond[90].AheadNow![0];
        Assert.Equal(("Big River", "on the line"), (river.Name, river.OffTrack));
    }

    [Fact]
    public void Passed_places()
    {
        Assert.Equal(["Old Mine"], test.Names(guideBookAtSecond[90].Passed));
        Assert.Equal(["Big River", "Old Mine"], test.Names(guideBookAtSecond[239].Passed));
    }

    [Fact]
    public void The_skyline_only_shows_peaks_ahead()
    {
        Assert.Equal(["Big One"], guideBookAtSecond[0].Skyline!.Select(peak => peak.Name));
        Assert.Equal(12, guideBookAtSecond[0].Skyline![0].Clock);
    }

    [Fact]
    public void Course_and_fields()
    {
        var guideBook = guideBookAtSecond[90];

        Assert.Equal(("north", 1.0), (guideBook.CourseName, guideBook.Straightness));
        Assert.Null(guideBook.OnGround);
    }
}
