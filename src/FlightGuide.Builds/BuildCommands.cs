using FlightGuide.Builds.Publishing;

namespace FlightGuide.Builds;

/// <summary>What the update app can do, by the word you type.</summary>
internal sealed class BuildCommands(AppFolders folders, DataBuilder builder, DataPublisher publisher, ReleaseSigning signing, Func<string, bool> confirm)
{
    private const int Worked = 0;
    private const int Failed = 1;
    private const int UnknownCommand = 2;

    public static IReadOnlyList<(string Name, string What)> All { get; } =
    [
        ("wiki", "Build Wikipedia"),
        ("atlas", "Only renew which places are on Atlas Obscura"),
        ("fame", "Only renew how famous each place is"),
        ("borders", "Build the borders"),
        ("planet", "Download the world map file (about 95 GB)"),
        ("map", "Build the map from the world map file (or \"map some.osm.pbf\": from that one, into map-some.sqlite, to compare)"),
        ("publish", "Put the data files on GitHub, for all users (it asks first)"),
        ("undo", "Go back to the data files that were on GitHub before the last publish (it asks first)"),
        ("key", "Make the key that signs releases (once)"),
        ("sign", "Sign a draft release, such as \"sign v1.1.0\""),
    ];

    /// <summary>Does it and shows how it goes in the console and in data\build.log. Returns the exit code: 0 when it worked.</summary>
    public int Run(string name, string? argument)
    {
        var logPath = folders.Writable(folders.Data, "build.log");
        Directory.CreateDirectory(folders.Data);
        File.WriteAllText(logPath, "");
        void Report(string message)
        {
            var line = $"{DateTime.Now:HH:mm:ss} {message}";
            Console.WriteLine(line);
            File.AppendAllText(logPath, line + Environment.NewLine);
        }

        if (WorkFor(name, argument) is not { } work)
        {
            Report($"Unknown command '{name}'. Use: {string.Join(", ", All.Select(command => command.Name))}.");
            return UnknownCommand;
        }

        try
        {
            work(Report);
            return Worked;
        }
        catch (Exception problem)
        {
            Report($"It stopped: {problem.Message}");
            return Failed;
        }
    }

    private Action<Action<string>>? WorkFor(string name, string? argument) => name switch
    {
        "wiki" => builder.BuildWikipedia,
        "atlas" => builder.UpdateAtlasObscura,
        "fame" => builder.UpdateFame,
        "borders" => builder.BuildBorders,
        "planet" => builder.DownloadPlanet,
        "map" when argument is not null => report => builder.BuildMapFromExtract(FindExtract(argument), report),
        "map" => builder.BuildMap,
        "publish" => report => publisher.Publish(report, confirm),
        "undo" => report => publisher.Undo(report, confirm),
        "key" => signing.CreateKey,
        "sign" => report => signing.Sign(argument, report),
        _ => null,
    };

    /// <summary>The map file asked for: from where the command runs, or else from the root of the repository ("data\downloads\x.osm.pbf").</summary>
    private string FindExtract(string asked)
    {
        var here = Path.GetFullPath(asked);
        var fromProject = Path.GetFullPath(Path.Combine(folders.Root, asked));
        return File.Exists(here) || !File.Exists(fromProject) ? here : fromProject;
    }
}
