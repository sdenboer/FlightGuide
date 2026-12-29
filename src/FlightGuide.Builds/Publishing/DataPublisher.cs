using FlightGuide.Downloads;

namespace FlightGuide.Builds.Publishing;

/// <summary>
/// Puts the data files online. FlightGuide only knows of what is in data.json, so that goes last, when GitHub has everything else
/// undamaged: whatever goes wrong before that, users keep what was online. The files of the version before stay online too,
/// with their own data.json under another name, so <see cref="Undo"/> can go back to them.
/// </summary>
internal sealed class DataPublisher(AppFolders folders, GitHubFiles packer, IDataRelease release)
{
    public const string PreviousIndexFileName = "data-previous.json";

    /// <summary>Where a data.json is written that goes online. Not in data\github itself: the one there says what is packed.</summary>
    private string IndexFolder => folders.Writable(packer.Folder, "index");

    /// <param name="confirm">Asks the maintainer.</param>
    public void Publish(Action<string> report, Func<string, bool> confirm)
    {
        var packed = packer.Make(report);
        var filesBefore = release.Files();
        var online = ReadIndex(filesBefore, DataIndex.FileName);
        var changed = packed.Files.Where(file => !IsOnline(file, online)).ToList();
        if (changed.Count == 0)
        {
            report("done: GitHub has all of this already");
            return;
        }

        foreach (var file in changed)
        {
            ReportChange(file, online, report);
        }

        if (!confirm("Put this on GitHub, for all users?"))
        {
            report("stopped: nothing is changed on GitHub");
            return;
        }

        if (filesBefore is null)
        {
            release.Create();
        }

        UploadParts(packed, filesBefore ?? [], report);
        release.Upload(Path.Combine(packer.Folder, GitHubFiles.LicencesFileName));
        CheckParts(packed);
        if (online is not null)
        {
            UploadIndex(PreviousIndexFileName, online);
        }

        UploadIndex(DataIndex.FileName, packed);
        DeletePartsNotIn([packed, online ?? ReadIndex(filesBefore, PreviousIndexFileName)]);
        report("done: it is online, and FlightGuide shows it as an update");
    }

    /// <summary>Makes the version before the one that is online now. Who has the newest one already keeps it.</summary>
    public void Undo(Action<string> report, Func<string, bool> confirm)
    {
        var previous = ReadIndex(release.Files(), PreviousIndexFileName)
            ?? throw new InvalidOperationException("There is no version before this one on GitHub.");
        CheckParts(previous);
        foreach (var file in previous.Files)
        {
            report($"{file.Kind}: built {file.Built}");
        }

        if (!confirm("Go back to these on GitHub, for all users?"))
        {
            report("stopped: nothing is changed on GitHub");
            return;
        }

        UploadIndex(DataIndex.FileName, previous);
        report("done: these are online again");
    }

    private DataIndex? ReadIndex(IReadOnlyList<OnlineFile>? files, string name) =>
        files is not null && files.Any(file => file.Name == name) ? DataIndex.Read(release.ReadText(name)) : null;

    private static bool IsOnline(PackedFile file, DataIndex? online) =>
        online is not null && online.Files.Any(there => there.Kind == file.Kind && there.Built == file.Built && there.Parts.SequenceEqual(file.Parts));

    private static void ReportChange(PackedFile file, DataIndex? online, Action<string> report)
    {
        var there = online?.Files.FirstOrDefault(there => there.Kind == file.Kind);
        if (there is not null && string.CompareOrdinal(there.Built, file.Built) > 0)
        {
            throw new InvalidOperationException($"{file.Kind}: the one on GitHub ({there.Built}) is newer than yours ({file.Built}).");
        }

        report($"{file.Kind}: built {file.Built}, {file.PackedBytes / 1e6:N0} MB to download; online now: {there?.Built ?? "nothing"}");
    }

    /// <summary>Not those that are there already, so a publish that was stopped goes on where it was.</summary>
    private void UploadParts(DataIndex packed, IReadOnlyList<OnlineFile> there, Action<string> report)
    {
        var missing = PartsOf(packed).Where(part => !there.Contains(AsOnline(part))).ToList();
        for (var i = 0; i < missing.Count; i++)
        {
            report($"uploading {i + 1} of {missing.Count}: {missing[i].Name} ({missing[i].Bytes / 1e6:N0} MB)");
            release.Upload(Path.Combine(packer.Folder, missing[i].Name));
        }
    }

    private void CheckParts(DataIndex index)
    {
        var there = release.Files() ?? [];
        var damaged = PartsOf(index).Where(part => !there.Contains(AsOnline(part))).Select(part => part.Name).ToList();
        if (damaged.Count > 0)
        {
            throw new InvalidOperationException($"Not complete on GitHub: {string.Join(", ", damaged)}. Users keep what was online. Try again.");
        }
    }

    private void UploadIndex(string name, DataIndex index)
    {
        Directory.CreateDirectory(IndexFolder);
        var path = Path.Combine(IndexFolder, name);
        File.WriteAllText(path, index.Write());
        release.Upload(path);
    }

    private void DeletePartsNotIn(IEnumerable<DataIndex?> kept)
    {
        var needed = kept.OfType<DataIndex>().SelectMany(PartsOf).Select(part => part.Name)
            .Concat([DataIndex.FileName, PreviousIndexFileName, GitHubFiles.LicencesFileName])
            .ToHashSet();
        foreach (var old in (release.Files() ?? []).Where(file => !needed.Contains(file.Name)))
        {
            release.Delete(old.Name);
        }
    }

    private static IEnumerable<FilePart> PartsOf(DataIndex index) => index.Files.SelectMany(file => file.Parts);

    private static OnlineFile AsOnline(FilePart part) => new(part.Name, part.Bytes, part.Sha256);
}
