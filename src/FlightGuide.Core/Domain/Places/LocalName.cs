namespace FlightGuide.Core.Domain.Places;

/// <summary>The name of a place, for the voice. Language is the one to say its unknown words in ("nl", "de", ...); null: as it is.</summary>
public sealed record LocalName(string Name, string? Language)
{
    public const string English = "en";
}
