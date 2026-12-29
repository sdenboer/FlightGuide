namespace FlightGuide.Core.Domain.Places;

/// <summary>What you are over: the province or state in its country, and the landscapes.</summary>
/// <param name="Landscapes">Their Wikidata numbers, the smallest first.</param>
public sealed record AreasBelow(Locality Region, IReadOnlyList<string> Landscapes)
{
    public bool AreTheSameAs(AreasBelow? other) => other is not null && Region == other.Region && Landscapes.SequenceEqual(other.Landscapes);
}
