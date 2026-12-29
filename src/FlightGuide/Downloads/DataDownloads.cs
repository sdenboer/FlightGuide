using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Downloads;

/// <summary>
/// Gets the finished data files from the "data" release on GitHub (FlightGuide.Builds makes them). Each part is checked when it is in. A
/// download that was stopped goes on where it was: the name of a part has the time of the build in it, so two builds are never mixed.
/// </summary>
internal sealed class DataDownloads(HttpClient http, AppFolders folders, string address = DataDownloads.Address) : IDataDownloads
{
    public const string ReleaseTag = "data";
    public const string Address = $"{AppVersion.ProjectPage}/releases/download/{ReleaseTag}/";

    private const long ReportEveryBytes = 10_000_000;
    private const int UnpackBufferBytes = 1024 * 1024;

    public IReadOnlyList<PublishedFile> Published() =>
        [.. ReadIndex().Files.Select(file => new PublishedFile(file.Kind, file.Built, file.PackedBytes))];

    public void Download(DataKind kind, Action<DownloadProgress> report)
    {
        var file = ReadIndex().Files.FirstOrDefault(file => file.Kind == kind) ?? throw new InvalidOperationException("It is not online yet.");
        CheckFreeSpace(file);
        Directory.CreateDirectory(folders.Writable(folders.Downloads));
        var paths = new List<string>();
        var before = 0L;
        foreach (var part in file.Parts)
        {
            var bytesBefore = before;
            paths.Add(DownloadPart(part, done => report(new DownloadProgress(DownloadStep.Downloading, bytesBefore + done, file.PackedBytes))));
            before += part.Bytes;
        }

        var target = PathOf(kind);
        Unpack(paths, file.Bytes, target + ".new", report);
        FileSwap.Replace(target + ".new", target);
        if (kind == DataKind.Borders)
        {
            File.WriteAllText(folders.Writable(folders.BordersBuilt), file.Built);
        }

        paths.ForEach(File.Delete);
    }

    private DataIndex ReadIndex()
    {
        using var response = AskForIndex();
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException("There is no data online yet.");
        }

        response.EnsureSuccessStatusCode();
        var index = DataIndex.Read(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        return index.Format == DataIndex.CurrentFormat ? index : throw new InvalidOperationException("Update FlightGuide first: the data is for a newer version.");
    }

    private HttpResponseMessage AskForIndex()
    {
        try
        {
            return Ask(DataIndex.FileName, from: 0);
        }
        catch (Exception problem) when (problem is HttpRequestException or TaskCanceledException)
        {
            throw new InvalidOperationException("GitHub does not answer. Is there an internet connection?", problem);
        }
    }

    /// <summary>The old file is only replaced at the end, so for a while there are the parts, the new file and the old one.</summary>
    private void CheckFreeSpace(PackedFile file)
    {
        var needed = file.Bytes + file.Parts.Where(part => !File.Exists(PathOf(part))).Sum(part => part.Bytes);
        if (new DriveInfo(Path.GetPathRoot(folders.Data)!).AvailableFreeSpace < needed)
        {
            throw new InvalidOperationException($"Needs {needed / 1e9:N1} GB free.");
        }
    }

    /// <returns>Where the part is.</returns>
    private string DownloadPart(FilePart part, Action<long> report)
    {
        var path = PathOf(part);
        if (File.Exists(path))
        {
            return path;                                     // checked before it got its name
        }

        var unfinished = DownloadedFile.PartOf(path);
        var have = File.Exists(unfinished) ? new FileInfo(unfinished).Length : 0;
        if (have < part.Bytes)
        {
            GetRest(part, path, have, report);
        }

        if (Sha256Of(unfinished) != part.Sha256)
        {
            File.Delete(unfinished);
            throw new InvalidOperationException("The download was damaged. Try again.");
        }

        File.Move(unfinished, path);
        return path;
    }

    private void GetRest(FilePart part, string path, long have, Action<long> report)
    {
        try
        {
            using var response = Ask(part.Name, have);
            response.EnsureSuccessStatusCode();
            var goesOn = response.StatusCode == HttpStatusCode.PartialContent;
            DownloadedFile.SaveToPartAsync(response, path, ReportEveryBytes, report, CancellationToken.None, goesOn ? have : 0).GetAwaiter().GetResult();
        }
        catch (Exception problem) when (problem is HttpRequestException or HttpIOException or TimeoutException or TaskCanceledException)
        {
            throw new InvalidOperationException("The connection was lost. Try again to go on where it stopped.", problem);
        }
    }

    private HttpResponseMessage Ask(string name, long from)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address + name);
        if (from > 0)
        {
            request.Headers.Range = new RangeHeaderValue(from, null);
        }

        return http.Send(request, HttpCompletionOption.ResponseHeadersRead);
    }

    private static void Unpack(IReadOnlyList<string> parts, long bytes, string target, Action<DownloadProgress> report)
    {
        using var packed = new GZipStream(new JoinedFiles(parts), CompressionMode.Decompress);
        using var unpacked = File.Create(target);
        var buffer = new byte[UnpackBufferBytes];
        var done = 0L;
        int read;
        while ((read = packed.Read(buffer)) > 0)
        {
            unpacked.Write(buffer, 0, read);
            done += read;
            report(new DownloadProgress(DownloadStep.Unpacking, done, bytes));
        }

        if (done != bytes)
        {
            throw new InvalidOperationException("The download is not complete. Try again.");
        }
    }

    private static string Sha256Of(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(file));
    }

    /// <summary>The name comes from the internet: it may not point to another folder.</summary>
    private string PathOf(FilePart part) => Path.GetFileName(part.Name) == part.Name
        ? folders.Writable(folders.Downloads, part.Name)
        : throw new InvalidOperationException($"Refusing a file with this name: {part.Name}");

    private string PathOf(DataKind kind) => folders.Writable(kind switch
    {
        DataKind.Map => folders.Map,
        DataKind.Wikipedia => folders.Wikipedia,
        _ => folders.Borders,
    });
}
