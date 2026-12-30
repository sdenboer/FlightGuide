using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Tests.Fakes;

/// <summary>Look and find that remember how they were asked.</summary>
internal sealed class FakeLookAndFind : ILookAndFind
{
    public List<(int? Clock, double? DistanceNm, GuideBook GuideBook)> Looks { get; } = [];

    public List<string> Finds { get; } = [];

    public PlaceAnswer Look(GuideBook guideBook, int? clock, double? distanceNm)
    {
        Looks.Add((clock, distanceNm, guideBook));
        return new PlaceAnswer([new ToolPlace("A12", "highway", 1.0, 2, "ahead on the right", null, null)], null);
    }

    public PlaceAnswer Find(GuideBook guideBook, string name)
    {
        Finds.Add(name);
        return new PlaceAnswer([], "nothing");
    }
}
