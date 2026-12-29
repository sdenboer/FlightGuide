using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using FlightGuide.Builds.Publishing;
using FlightGuide.Core.Domain.Data;
using FlightGuide.Downloads;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests;

/// <summary>
/// The maintainer's PC with built data files, a pretend GitHub that has whatever is in data\github there, and the PC of somebody who downloads them.
/// </summary>
internal sealed class PublishedData : IDisposable
{
    public const string Built = "2026-12-28 15:35";
    public const int MostBytesInAPart = 1000;

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-published-");

    public PublishedData()
    {
        Builder = new AppFolders(folder.CreateSubdirectory("builder").FullName);
        User = new AppFolders(folder.CreateSubdirectory("user").FullName);
        Directory.CreateDirectory(Builder.Data);
        MakeDatabase(Builder.Map, Built);
        MakeDatabase(Builder.Wikipedia, Built);
        File.WriteAllText(Builder.Borders, "[]");
        File.WriteAllText(Builder.BordersBuilt, Built);
        Downloads = new DataDownloads(new HttpClient(new FakeHttpHandler((request, _) => Answer(request))), User, "http://test/");
    }

    public AppFolders Builder { get; }

    public AppFolders User { get; }

    public DataDownloads Downloads { get; }

    /// <summary>What was asked: the file, and from which byte.</summary>
    public List<(string Name, long From)> Asked { get; } = [];

    public string GitHubFolder => Path.Combine(Builder.Data, "github");

    public GitHubFiles Packer => new(Builder, MostBytesInAPart);

    public void Pack() => Packer.Make(_ => { });

    /// <summary>With some bytes that do not get smaller, so there is more than one part.</summary>
    public static void MakeDatabase(string path, string built)
    {
        using var db = Database.CreateNew(path);
        db.Run("CREATE TABLE noise (bytes BLOB)");
        db.Run("INSERT INTO noise VALUES ($bytes)", ("$bytes", RandomNumberGenerator.GetBytes(3 * MostBytesInAPart)));
        db.SaveInfo("built", built);
    }

    public string[] PartsOf(DataKind kind) =>
        [.. Directory.GetFiles(GitHubFolder, $"{kind}-*".ToLowerInvariant()).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];

    public void Dispose() => folder.Delete(recursive: true);

    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        var name = Path.GetFileName(request.RequestUri!.AbsolutePath);
        var from = request.Headers.Range?.Ranges.Single().From ?? 0;
        Asked.Add((name, from));
        var path = Path.Combine(GitHubFolder, name);
        if (!File.Exists(path))
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        var bytes = File.ReadAllBytes(path);
        var answer = new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK) { Content = new ByteArrayContent(bytes[(int)from..]) };
        if (from > 0)
        {
            answer.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, bytes.Length - 1, bytes.Length);
        }

        return answer;
    }
}
