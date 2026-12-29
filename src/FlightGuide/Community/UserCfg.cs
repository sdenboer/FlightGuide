using System.Text.RegularExpressions;

namespace FlightGuide.Community;

/// <summary>The settings file of MSFS 2024, which says where the sim keeps its add-ons.</summary>
internal static partial class UserCfg
{
    /// <summary>Of the Steam and of the Microsoft Store edition: https://devsupport.flightsimulator.com/t/9988.</summary>
    public static IReadOnlyList<string> FilesOnThisPc { get; } =
    [
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft Flight Simulator 2024", "UserCfg.opt"),
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Packages", "Microsoft.Limitless_8wekyb3d8bbwe", "LocalCache", "UserCfg.opt"),
    ];

    /// <summary>The Community folder of the sim with this file. Null when the file or the folder is not there.</summary>
    public static string? CommunityFolderIn(string userCfgFile)
    {
        if (!File.Exists(userCfgFile))
        {
            return null;
        }

        var packages = InstalledPackagesPath().Match(ReadWhileTheSimRuns(userCfgFile)).Groups["path"].Value;
        if (!Path.IsPathFullyQualified(packages))
        {
            return null;
        }

        var community = Path.GetFullPath(Path.Combine(packages, "Community"));
        return Directory.Exists(community) ? community : null;
    }

    private static string ReadWhileTheSimRuns(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [GeneratedRegex(@"^[ \t]*InstalledPackagesPath[ \t]+""(?<path>[^""\r\n]+)""", RegexOptions.Multiline)]
    private static partial Regex InstalledPackagesPath();
}
