namespace FlightGuide.Core.Domain.Places;

/// <summary>
/// The name of a place nearby, for the voice. Language is the Wikipedia language of its article ("nl", "en", ...);
/// null for a map name, which is always in the local language.
/// </summary>
public sealed record LocalName(string Name, string? Language)
{
    public const string English = "en";
}
