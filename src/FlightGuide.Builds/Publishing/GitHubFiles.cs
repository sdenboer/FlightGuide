using System.IO.Compression;
using FlightGuide.Core.Domain.Data;
using FlightGuide.Data;
using FlightGuide.Downloads;

namespace FlightGuide.Builds.Publishing;

/// <summary>
/// Packs the built data files into data\github, with the data.json that says what there is. <see cref="DataPublisher"/> puts them online. A
/// data file that was not built again keeps its parts, so they need no new upload.
/// </summary>
/// <param name="mostBytesInAPart">GitHub takes files of less than 2 GiB.</param>
internal sealed class GitHubFiles(AppFolders folders, long mostBytesInAPart = 1_900_000_000)
{
    public const string LicencesFileName = "data-licences.txt";

    public string Folder => folders.Writable(folders.Data, "github");

    private string IndexPath => Path.Combine(Folder, DataIndex.FileName);

    /// <returns>What is packed now.</returns>
    public DataIndex Make(Action<string> report)
    {
        Directory.CreateDirectory(Folder);
        var before = File.Exists(IndexPath) ? DataIndex.Read(File.ReadAllText(IndexPath)).Files : [];
        var built = new DataFilesOnDisk(folders.Map, folders.Wikipedia, folders.Borders, folders.BordersBuilt).Read();
        List<PackedFile> files =
        [
            FileFor(DataKind.Map, folders.Map, built.Map.Built, before, report),
            FileFor(DataKind.Wikipedia, folders.Wikipedia, built.Wikipedia.Built, before, report),
            FileFor(DataKind.Borders, folders.Borders, built.Borders.Built, before, report),
        ];
        var index = new DataIndex(DataIndex.CurrentFormat, files);
        File.WriteAllText(IndexPath, index.Write());
        WriteLicences();
        DeletePartsNotIn(files, before);
        report($"packed: {files.Sum(file => file.Parts.Count)} files in {Folder}");
        return index;
    }

    private void WriteLicences()
    {
        using var licences = typeof(GitHubFiles).Assembly.GetManifestResourceStream(LicencesFileName)!;
        using var file = File.Create(Path.Combine(Folder, LicencesFileName));
        licences.CopyTo(file);
    }

    private PackedFile FileFor(DataKind kind, string path, string? built, IReadOnlyList<PackedFile> before, Action<string> report)
    {
        if (built is null)
        {
            throw new InvalidOperationException($"{kind} is not built yet. Build it first.");
        }

        var same = before.FirstOrDefault(file => file.Kind == kind && file.Built == built);
        if (same is not null && same.Parts.All(part => File.Exists(Path.Combine(Folder, part.Name))))
        {
            report($"{kind}: not changed");
            return same;
        }

        return Pack(kind, path, built, report);
    }

    private PackedFile Pack(DataKind kind, string path, string built, Action<string> report)
    {
        using var source = File.OpenRead(path);
        var name = $"{kind}-{built}".ToLowerInvariant().Replace(' ', '-').Replace(":", "");              // "map-2026-12-28-1535"
        var parts = new PartsWriter(Folder, name, mostBytesInAPart);
        var percent = new PercentReport(share => report($"{kind}: packing ({share}%)"));
        using (var packed = new GZipStream(parts, CompressionLevel.Optimal))
        {
            var buffer = new byte[1024 * 1024];
            int read;
            while ((read = source.Read(buffer)) > 0)
            {
                packed.Write(buffer, 0, read);
                percent.Update((double)source.Position / source.Length);
            }
        }

        return new PackedFile(kind, built, source.Length, parts.Parts);
    }

    private void DeletePartsNotIn(IReadOnlyList<PackedFile> files, IReadOnlyList<PackedFile> before)
    {
        var needed = files.SelectMany(file => file.Parts).Select(part => part.Name).ToHashSet();
        foreach (var old in before.SelectMany(file => file.Parts).Where(part => !needed.Contains(part.Name)))
        {
            File.Delete(Path.Combine(Folder, old.Name));
        }
    }
}
