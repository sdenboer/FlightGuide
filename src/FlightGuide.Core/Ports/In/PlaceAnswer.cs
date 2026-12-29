namespace FlightGuide.Core.Ports.In;

/// <summary>
/// A place as the look and find tools tell it: how far, at what clock position and on which side, seen from the plane. CloseSpelling (true):
/// find found no name with what was asked in it, and this name is spelled close to it.
/// </summary>
public sealed record ToolPlace(string Name, string Type, double DistNm, int Clock, string Side, bool? Below, bool? Wikipedia, bool? CloseSpelling = null);

/// <summary>What a tool answers: places, or a sentence saying there are none.</summary>
public sealed record PlaceAnswer(IReadOnlyList<ToolPlace> Places, string? Nothing);
