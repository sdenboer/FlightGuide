using System.Reflection;

namespace FlightGuide;

/// <summary>
/// Where things are. Everything FlightGuide writes is inside its data folder. Only the toolbar addons go
/// elsewhere (<see cref="Community.CommunityFolders"/>).
/// </summary>
/// <param name="Root">The root of the repository, or in the portable version the folder of the exe.</param>
/// <param name="IsPortable">The version in the zip, made with -p:Portable=true.</param>
internal sealed record AppFolders(string Root, bool IsPortable = false)
{
    private const string SolutionFile = "FlightGuide.slnx";

    private const string DataFolder = "data";

    public string Data { get; init; } = Path.Combine(Root, DataFolder);

    public string Downloads => Path.Combine(Data, "downloads");

    public string Map => Path.Combine(Data, "map.sqlite");

    public string Wikipedia => Path.Combine(Data, "wiki.sqlite");

    public string Borders => Path.Combine(Data, "regions.json");

    /// <summary>When the borders were built: a line of text, because their own file has no place for it.</summary>
    public string BordersBuilt => Path.Combine(Data, "regions-built.txt");

    /// <summary>
    /// The program that Claude Desktop starts. In the repository that is the published copy (tools\publish.ps1), so a build never
    /// has to overwrite a running exe.
    /// </summary>
    public string ClaudeToolsExe => Path.Combine(IsPortable ? Root : Path.Combine(Root, "artifacts", "publish"), "tools", "FlightGuide.ClaudeTools.exe");

    /// <summary>
    /// The one gate for everything this app writes: a path inside <see cref="Data"/> comes back as it is, any other (a path with ..\\ in it,
    /// say) is refused. Every file the app writes is named through here.
    /// </summary>
    public string Writable(params string[] pathParts)
    {
        var path = Path.GetFullPath(Path.Combine(pathParts));
        var data = Path.GetFullPath(Data).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!(path + Path.DirectorySeparatorChar).StartsWith(data, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Refusing to write outside {Data}: {path}");
        }

        return path;
    }

    public static AppFolders Find() =>
        Of(AppContext.BaseDirectory, IsBuiltPortable(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    /// <summary>
    /// The portable version uses the folder of the exe. Its data is in AppData, so that a new version finds it wherever it is unzipped. But a
    /// data folder beside the exe comes first: version 1.1 and before made one, and a pilot can make one to keep the data on another drive.
    /// Otherwise it is the root of the repository, the folder with the solution file, whatever it is called: the exe is somewhere below it.
    /// </summary>
    public static AppFolders Of(string exeFolder, bool isPortable, string appData)
    {
        if (isPortable)
        {
            var portable = new AppFolders(Path.TrimEndingDirectorySeparator(exeFolder), IsPortable: true);
            return Directory.Exists(portable.Data) ? portable : portable with { Data = Path.Combine(appData, "FlightGuide") };
        }

        for (var folder = new DirectoryInfo(exeFolder); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, SolutionFile)))
            {
                return new AppFolders(folder.FullName);
            }
        }

        throw new DirectoryNotFoundException($"Cannot find {SolutionFile} in a folder above {exeFolder}");
    }

    private static bool IsBuiltPortable() =>
        typeof(AppFolders).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Any(fact => fact is { Key: "Portable", Value: "true" });
}
