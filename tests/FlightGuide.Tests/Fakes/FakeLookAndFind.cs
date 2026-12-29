using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Tests.Fakes;

/// <summary>Look and find that remember how they were asked.</summary>
internal sealed class FakeLookAndFind : ILookAndFind
{
    public List<(int? Clock, double? DistanceNm, FlightNotes Notes)> Looks { get; } = [];

    public List<string> Finds { get; } = [];

    public PlaceAnswer Look(FlightNotes notes, int? clock, double? distanceNm)
    {
        Looks.Add((clock, distanceNm, notes));
        return new PlaceAnswer([new ToolPlace("A12", "highway", 1.0, 2, "ahead on the right", null, null)], null);
    }

    public PlaceAnswer Find(FlightNotes notes, string name)
    {
        Finds.Add(name);
        return new PlaceAnswer([], "nothing");
    }
}
