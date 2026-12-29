namespace FlightGuide.Core.Ports.Out;

/// <param name="Text">As the guide wrote it, before the voice made it sayable: with "1482", and local names with their IPA.</param>
/// <param name="EndedAt">Null while the voice is still saying it.</param>
public sealed record SpokenSentence(string Text, DateTimeOffset? EndedAt);
