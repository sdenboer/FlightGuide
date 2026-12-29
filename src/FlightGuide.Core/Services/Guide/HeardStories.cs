using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Core.Services.Guide;

/// <summary>Remembers the stories you heard, also on earlier flights, so new ones come first. Of the oldest ones it forgets that you heard them.</summary>
internal sealed class HeardStories(IHeardStoriesStore store)
{
    /// <summary>Months of flying an hour a day.</summary>
    public const int MostRemembered = 2000;

    private readonly List<HeardStory> heard = [.. store.Load()];                  // the latest last

    public int Count => heard.Count;

    /// <summary>Lower is longer ago; below zero for a story you never heard.</summary>
    public int HowRecent(HeardStory story) => heard.LastIndexOf(story);

    public void Add(HeardStory story)
    {
        heard.Remove(story);
        heard.Add(story);
        heard.RemoveRange(0, Math.Max(0, heard.Count - MostRemembered));
        store.Save(heard);
    }
}
