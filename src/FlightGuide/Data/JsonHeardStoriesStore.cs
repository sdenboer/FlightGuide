using System.Text.Encodings.Web;
using System.Text.Json;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Data;

/// <summary>
/// The stories you heard, in a small file. Delete it and every story is new again. Of a damaged file a copy is kept. When it cannot be read
/// or written, the guide goes on without it.
/// </summary>
internal sealed class JsonHeardStoriesStore(string path, Action<string> log) : IHeardStoriesStore
{
    private static readonly JsonSerializerOptions FileOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,                // "Zürich" stays readable
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public IReadOnlyList<HeardStory> Load()
    {
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            var saved = JsonSerializer.Deserialize<List<SavedStory?>>(File.ReadAllText(path), FileOptions) ?? throw new JsonException("The file has no list in it.");
            return [.. saved.Select(story => story?.ToHeardStory() ?? throw new JsonException("A story in the list is empty."))];
        }
        catch (JsonException)
        {
            File.Copy(path, path + ".broken", overwrite: true);
            log($"The list of stories you heard has a mistake in it, so every story is new again. Your file is kept as {Path.GetFileName(path)}.broken.");
            return [];
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            log($"The list of stories you heard could not be read, so every story is new again: {problem.Message}");
            return [];
        }
    }

    /// <summary>Through a new file, so a crash halfway never leaves half a file.</summary>
    public void Save(IReadOnlyList<HeardStory> stories)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path + ".new", JsonSerializer.Serialize(stories.Select(story => new SavedStory(story.Article.Language, story.Article.Title, story.Topic)), FileOptions));
            File.Move(path + ".new", path, overwrite: true);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            log($"The list of stories you heard could not be saved: {problem.Message}");
        }
    }

    private sealed record SavedStory(string Language, string Title, string Topic)
    {
        public HeardStory ToHeardStory() => new(new ArticleTitle(Language, Title), Topic);
    }
}
