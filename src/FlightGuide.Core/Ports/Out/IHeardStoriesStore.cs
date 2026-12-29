using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Ports.Out;

/// <summary>The stories you heard on every flight, the latest last.</summary>
public interface IHeardStoriesStore
{
    /// <summary>Empty when there is nothing saved, or nothing that can be read.</summary>
    IReadOnlyList<HeardStory> Load();

    void Save(IReadOnlyList<HeardStory> stories);
}
