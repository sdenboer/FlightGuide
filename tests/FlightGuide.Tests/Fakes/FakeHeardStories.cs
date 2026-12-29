using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

internal sealed class FakeHeardStories : IHeardStoriesStore
{
    public IReadOnlyList<HeardStory> Saved { get; set; } = [];

    public IReadOnlyList<HeardStory> Load() => Saved;

    public void Save(IReadOnlyList<HeardStory> stories) => Saved = [.. stories];
}
