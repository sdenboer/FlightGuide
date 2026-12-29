using FlightGuide.Core.Domain.Filters;
using FlightGuide.Data;

namespace FlightGuide.Tests.Data;

/// <summary>filters.json: your tour, Fame step and own tours, also while an editor has the file open or left a mistake in it.</summary>
public sealed class JsonActiveFiltersStoreTests : IDisposable
{
    private static readonly SavedFilterChoices History = SavedFilterChoices.Nothing with { Tour = "history", Fame = "national" };

    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-filters-").FullName;
    private readonly JsonActiveFiltersStore store;

    public JsonActiveFiltersStoreTests() => store = new JsonActiveFiltersStore(FilePath);

    private string FilePath => Path.Combine(folder, "filters.json");

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void What_is_saved_is_there_after_a_restart()
    {
        store.Save(History);

        var afterRestart = new JsonActiveFiltersStore(FilePath).Saved;

        Assert.Equal(("history", "national"), (afterRestart.Tour, afterRestart.Fame));
    }

    [Fact]
    public void While_an_editor_has_the_file_locked_the_choices_stay_and_the_change_is_read_afterwards()
    {
        store.Save(History);
        using (LockedAfterAChange("""{ "tour": "nature" }"""))
        {
            Assert.Equal("history", store.Saved.Tour);
        }

        Assert.Equal("nature", store.Saved.Tour);
    }

    [Fact]
    public void A_mistake_in_the_file_keeps_the_choices_and_a_copy_of_the_file()
    {
        store.Save(History);
        Edit("{ \"tour\": ");

        Assert.Equal("history", store.Saved.Tour);
        Assert.Equal("{ \"tour\": ", File.ReadAllText(FilePath + ".broken"));
    }

    private FileStream LockedAfterAChange(string text)
    {
        Edit(text);
        return new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
    }

    /// <summary>The time is moved on, because two writes can fall in the same tick of the clock.</summary>
    private void Edit(string text)
    {
        var changed = File.GetLastWriteTimeUtc(FilePath);
        File.WriteAllText(FilePath, text);
        File.SetLastWriteTimeUtc(FilePath, changed.AddSeconds(1));
    }
}
