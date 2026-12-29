using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Settings;

/// <summary>
/// Your settings, in three files that you can read and change in any editor: settings.json (the page), my-places.json (hidden and picked
/// places) and tuning.json (how the app works inside; the app never changes that one). What a file does not have keeps its default.
/// The files are read again when they change. A file with a mistake in it is reported, and a copy is kept before the app writes over it.
/// </summary>
internal sealed class JsonSettingsStore(string folder, Action<string> log, Action<string>? logDetail = null) : ISettingsStore
{
    private static readonly SettingsFile[] Files = [SettingsFile.Page, SettingsFile.MyPlaces, SettingsFile.Tuning];

    /// <summary>
    /// Someone new starts with the ranges following the flight, and without generative AI: that needs no account or key.
    /// </summary>
    private static readonly JsonObject NewUser = new() { ["rangeMode"] = nameof(RangeMode.Dynamic), ["useAi"] = false };

    private readonly Lock gate = new();
    private readonly Dictionary<SettingsFile, JsonObject> lastGood = [];
    private List<string> problems = [];
    private List<DateTime> changedWhenRead = [];
    private GuideSettings settings = new();

    private bool HasBeenRead => changedWhenRead.Count > 0;

    public GuideSettings Current
    {
        get
        {
            lock (gate)
            {
                if (!changedWhenRead.SequenceEqual(ChangedNow()))
                {
                    ReadChangedFiles();
                }

                return settings;
            }
        }
    }

    public IReadOnlyList<string> Problems
    {
        get
        {
            lock (gate)
            {
                return problems;
            }
        }
    }

    public void Save(GuideSettings newSettings)
    {
        lock (gate)
        {
            foreach (var file in new[] { SettingsFile.Page, SettingsFile.MyPlaces })
            {
                Write(file, newSettings);
                lastGood[file] = file.Read(File.ReadAllText(PathOf(file)));
            }

            var before = settings;
            settings = newSettings;
            changedWhenRead = ChangedNow();                        // not read again, so a warning about a mistake stays on the page
            LogChanges("Settings changed", before);
        }
    }

    /// <summary>While an editor is saving a file it cannot be read: the settings stay as they are, and the next look reads it again.</summary>
    private void ReadChangedFiles()
    {
        try
        {
            ReadFiles();
        }
        catch (Exception inUse) when (HasBeenRead && inUse is IOException or UnauthorizedAccessException)
        {
            // Not logged: the log asks for the settings, which would read the file again.
        }
    }

    private void ReadFiles()
    {
        var isFirstTime = !HasBeenRead;
        var changed = ChangedNow();
        var found = new List<string>();
        var values = new JsonObject();
        foreach (var file in Files)
        {
            foreach (var (setting, value) in Read(file, found))
            {
                values[setting] = value?.DeepClone();
            }
        }

        var before = settings;
        settings = SettingsFile.ToSettings(values);
        changedWhenRead = changed;
        var isNew = found.Except(problems).ToList();
        problems = found;

        // Last, because the log asks for the settings too.
        isNew.ForEach(log);
        LogChanges(isFirstTime ? "Settings that are not the default" : "Settings changed in a file", before);
    }

    private void LogChanges(string what, GuideSettings before)
    {
        var changes = SettingsFile.Changes(before, settings);
        if (changes.Count > 0)
        {
            logDetail?.Invoke($"{what}: {string.Join("; ", changes)}");
        }
    }

    /// <summary>The settings in a file. With a mistake in it: the ones it had before, or none, and the mistake goes to <paramref name="found"/>.</summary>
    private JsonObject Read(SettingsFile file, List<string> found)
    {
        var path = PathOf(file);
        if (!File.Exists(path))
        {
            return DefaultsOf(file);
        }

        try
        {
            return lastGood[file] = file.Read(File.ReadAllText(path));
        }
        catch (JsonException mistake)
        {
            var instead = lastGood.ContainsKey(file) ? "the values from before the mistake" : "the defaults";
            var kept = file == SettingsFile.Tuning ? "" : $" Your file is kept as {CopyAside(path, "broken")}.";
            found.Add($"{file.Name} has a mistake in it, so FlightGuide uses {instead}.{kept} ({mistake.Message})");
            return lastGood.GetValueOrDefault(file, DefaultsOf(file));
        }
    }

    private static JsonObject DefaultsOf(SettingsFile file) => file == SettingsFile.Page ? NewUser : [];

    /// <summary>Through a new file, so a crash halfway never leaves half a file.</summary>
    private void Write(SettingsFile file, GuideSettings values)
    {
        Directory.CreateDirectory(folder);
        var path = PathOf(file);
        File.WriteAllText(path + ".new", file.Write(values));
        File.Move(path + ".new", path, overwrite: true);
    }

    /// <summary>Copies a file next to itself, named after when it was last changed, so the same file is copied once. Returns the copy's name.</summary>
    private static string CopyAside(string path, string why)
    {
        var copy = $"{path}.{why}-{File.GetLastWriteTime(path).ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture)}";
        if (!File.Exists(copy))
        {
            File.Copy(path, copy);
        }

        return Path.GetFileName(copy);
    }

    private List<DateTime> ChangedNow() => [.. Files.Select(file => File.GetLastWriteTimeUtc(PathOf(file)))];

    private string PathOf(SettingsFile file) => Path.Combine(folder, file.Name);
}
