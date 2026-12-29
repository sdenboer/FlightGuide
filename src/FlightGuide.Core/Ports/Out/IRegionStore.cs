using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Ports.Out;

/// <summary>The country, the province or state, and the landscapes at a point.</summary>
public interface IRegionStore
{
    /// <exception cref="DataNotBuiltException">The borders have not been downloaded yet.</exception>
    Locality WhereIs(double latitude, double longitude);

    /// <summary>The Wikidata numbers of the deserts, mountain ranges and other landscapes at a point, the smallest first.</summary>
    /// <exception cref="DataNotBuiltException">The borders have not been downloaded yet.</exception>
    IReadOnlyList<string> LandscapesAt(double latitude, double longitude);
}
