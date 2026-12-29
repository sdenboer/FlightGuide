using FlightGuide.Core.Domain.Places;
using FlightGuide.Data;

namespace FlightGuide.Tests.Data;

/// <summary>heard-stories.json: what you heard on earlier flights.</summary>
public sealed class JsonHeardStoriesStoreTests : IDisposable
{
    private static readonly HeardStory[] Stories = [new(new ArticleTitle("en", "Battle of Zürich"), "battle"), new(new ArticleTitle("en", "Utah"), "past")];

    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-heard-").FullName;
    private readonly List<string> log = [];
    private readonly JsonHeardStoriesStore store;

    public JsonHeardStoriesStoreTests() => store = new JsonHeardStoriesStore(FilePath, log.Add);

    private string FilePath => Path.Combine(folder, "heard-stories.json");

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void What_is_saved_is_there_after_a_restart_in_the_same_order()
    {
        Assert.Empty(store.Load());

        store.Save(Stories);

        Assert.Equal(Stories, new JsonHeardStoriesStore(FilePath, log.Add).Load());
        Assert.Contains("Zürich", File.ReadAllText(FilePath));
        Assert.Empty(log);
    }

    [Theory]
    [InlineData("[ { \"language\": \"en\", ")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("""[ { "language": "en", "topic": "past" } ]""")]
    [InlineData("""{ "stories": 5 }""")]
    public void A_damaged_file_makes_every_story_new_and_a_copy_is_kept(string text)
    {
        File.WriteAllText(FilePath, text);

        Assert.Empty(store.Load());

        Assert.Equal(text, File.ReadAllText(FilePath + ".broken"));
        Assert.Single(log);
    }

    [Fact]
    public void A_file_that_cannot_be_read_or_written_is_only_logged()
    {
        store.Save(Stories);
        using var locked = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Empty(store.Load());
        store.Save([]);

        Assert.Equal(2, log.Count);
    }
}
