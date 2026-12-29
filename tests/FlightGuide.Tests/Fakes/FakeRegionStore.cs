using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>The country and province that a test says you are over.</summary>
internal sealed class FakeRegionStore : IRegionStore
{
    public Locality Answer { get; set; } = Locality.OverTheSea;

    /// <summary>What is at other spots than the plane's: the answer for a latitude, or null for the usual <see cref="Answer"/>.</summary>
    public Func<double, Locality?> AnswerAt { get; set; } = _ => null;

    /// <summary>The landscapes at a latitude.</summary>
    public Func<double, IReadOnlyList<string>> Landscapes { get; set; } = _ => [];

    public Exception? Failure { get; set; }

    /// <summary>What happens while the database is still searching.</summary>
    public Action? WhileSearching { get; set; }

    public int Asked { get; private set; }

    public Locality WhereIs(double latitude, double longitude)
    {
        Asked++;
        WhileSearching?.Invoke();
        return Failure is null ? AnswerAt(latitude) ?? Answer : throw Failure;
    }

    public IReadOnlyList<string> LandscapesAt(double latitude, double longitude) => Landscapes(latitude);
}
