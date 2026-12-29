using System.Diagnostics;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Community;

/// <summary>
/// FlightGuide's add-ons in the Community folder of the sim: the only place outside its own folder where FlightGuide writes. Everything else
/// there is left alone.
/// </summary>
/// <param name="shippedFilesOf">The files of an add-on as they come with this FlightGuide, by their path inside its folder.</param>
internal sealed class CommunityFolders(
    IReadOnlyList<string> userCfgFiles, Func<ToolbarAddon, IReadOnlyDictionary<string, byte[]>> shippedFilesOf, Func<bool> isSimRunning) : ISimAddons
{
    private const string SimProcess = "FlightSimulator2024";
    private const string NewOne = ".new";
    private const string OldOne = ".old";

    /// <summary>A link is not followed: what it points to is not FlightGuide's.</summary>
    private static readonly EnumerationOptions WithoutLinks = new() { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };

    public static CommunityFolders OfThisPc() =>
        new(UserCfg.FilesOnThisPc, AddonsInTheExe.FilesOf, () => Process.GetProcessesByName(SimProcess).Length > 0);

    public bool IsSimFound => Folders().Count > 0;

    public bool IsSimRunning => isSimRunning();

    public ToolbarAddonState StateOf(ToolbarAddon addon)
    {
        var places = PlacesOf(addon);
        if (!places.Any(Directory.Exists))
        {
            return ToolbarAddonState.NotInstalled;
        }

        return places.All(place => IsSame(shippedFilesOf(addon), place)) ? ToolbarAddonState.Installed : ToolbarAddonState.Outdated;
    }

    /// <summary>The new one is complete before the old one goes.</summary>
    public void Install(ToolbarAddon addon)
    {
        foreach (var place in PlacesOf(addon))
        {
            DeleteLeftovers(place);
            WriteFolder(shippedFilesOf(addon), place + NewOne);
            Replace(place);
        }
    }

    public void Remove(ToolbarAddon addon)
    {
        foreach (var place in PlacesOf(addon))
        {
            DeleteLeftovers(place);
            Replace(place);
        }
    }

    private List<string> Folders() =>
        [.. userCfgFiles.Select(UserCfg.CommunityFolderIn).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];

    private List<string> PlacesOf(ToolbarAddon addon) => [.. Folders().Select(community => PlaceIn(community, addon))];

    private static string PlaceIn(string community, ToolbarAddon addon)
    {
        var place = Path.GetFullPath(Path.Combine(community, addon.Folder));
        if (Path.GetDirectoryName(place) != community)
        {
            throw new InvalidOperationException($"Refusing to change a folder that is not directly in {community}: {place}");
        }

        return place;
    }

    /// <summary>
    /// Takes the old one away and puts the new one there, if there is one. Windows renames a folder whole or, when a file in it is open,
    /// not at all; deleting it would stop halfway.
    /// </summary>
    private void Replace(string place)
    {
        try
        {
            MoveIfThere(place, place + OldOne);
            MoveIfThere(place + NewOne, place);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            MoveIfThere(place + OldOne, place);
            DeleteLeftovers(place);
            if (IsSimRunning)
            {
                throw new AddonInUseException(problem);
            }

            throw;
        }

        DeleteLeftovers(place);
    }

    private static void MoveIfThere(string from, string to)
    {
        if (Directory.Exists(from))
        {
            Directory.Move(from, to);
        }
    }

    /// <summary>Of a link, Windows only deletes the link itself.</summary>
    private static void DeleteLeftovers(string place)
    {
        foreach (var leftover in new[] { place + NewOne, place + OldOne }.Where(Directory.Exists))
        {
            Directory.Delete(leftover, recursive: true);
        }
    }

    private static bool IsSame(IReadOnlyDictionary<string, byte[]> shipped, string installed)
    {
        if (!Directory.Exists(installed) || File.GetAttributes(installed).HasFlag(FileAttributes.ReparsePoint))
        {
            return false;
        }

        return FilesIn(installed).SetEquals(shipped.Keys)
            && shipped.All(file => File.ReadAllBytes(Path.Combine(installed, file.Key)).SequenceEqual(file.Value));
    }

    private static HashSet<string> FilesIn(string folder) =>
        Directory.EnumerateFiles(folder, "*", WithoutLinks).Select(file => Path.GetRelativePath(folder, file)).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static void WriteFolder(IReadOnlyDictionary<string, byte[]> files, string folder)
    {
        foreach (var (name, contents) in files)
        {
            var file = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, contents);
        }
    }
}
