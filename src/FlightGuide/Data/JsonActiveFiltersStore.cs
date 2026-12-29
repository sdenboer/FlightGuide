using System.Text.Json;
using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Data;

/// <summary>
/// Your tour, Fame step and own tours, in filters.json. The file is read again when it changes. When it cannot be read, the choices from
/// before stay, and of a damaged file a copy is kept.
/// </summary>
internal sealed class JsonActiveFiltersStore : IActiveFiltersStore
{
    private static readonly JsonSerializerOptions FileOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = true,
    };

    private readonly Lock gate = new();
    private readonly string path;
    private DateTime readAtUtc = DateTime.MinValue;
    private SavedFilterChoices? saved;

    public JsonActiveFiltersStore(string path) => this.path = path;

    public SavedFilterChoices Saved
    {
        get
        {
            lock (gate)
            {
                var changedAtUtc = ChangedAtUtc();
                return saved is null || changedAtUtc != readAtUtc ? ReadChangedFile(changedAtUtc) : saved;
            }
        }
    }

    public void Save(SavedFilterChoices choices)
    {
        lock (gate)
        {
            // Through a new file, so nobody ever reads half a file.
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(
                path + ".new", JsonSerializer.Serialize(new FileContents(choices.Tour, choices.Fame, choices.MyTours, choices.ExtraFocus), FileOptions));
            File.Move(path + ".new", path, overwrite: true);
            saved = choices;
            readAtUtc = ChangedAtUtc();
        }
    }

    private DateTime ChangedAtUtc() => File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;

    private SavedFilterChoices ReadChangedFile(DateTime changedAtUtc)
    {
        try
        {
            saved = ReadFile();
            readAtUtc = changedAtUtc;
        }
        catch (Exception inUse) when (saved is not null && inUse is IOException or UnauthorizedAccessException)
        {
            // An editor is still saving it: the next look reads it again.
        }

        return saved!;
    }

    private SavedFilterChoices ReadFile()
    {
        if (!File.Exists(path))
        {
            return SavedFilterChoices.Nothing;
        }

        try
        {
            var contents = JsonSerializer.Deserialize<FileContents>(File.ReadAllText(path), FileOptions);
            return new SavedFilterChoices(contents?.Tour, contents?.Fame, contents?.MyTours ?? SavedFilterChoices.Nothing.MyTours, contents?.ExtraFocus);
        }
        catch (JsonException)
        {
            File.Copy(path, path + ".broken", overwrite: true);
            return saved ?? SavedFilterChoices.Nothing;
        }
    }

    private sealed record FileContents(
        string? Tour, string? Fame, IReadOnlyDictionary<string, CustomTour>? MyTours, string? ExtraFocus = null);
}
