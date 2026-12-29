using System.Security.Cryptography;
using System.Text;
using FlightGuide.Builds.Publishing;

namespace FlightGuide.Tests.Fakes;

/// <summary>A release on a pretend GitHub.</summary>
internal sealed class FakeDataRelease : IDataRelease
{
    private Dictionary<string, byte[]>? files;

    /// <summary>The names, in the order they came in.</summary>
    public List<string> Uploaded { get; } = [];

    /// <summary>The connection is lost at this file.</summary>
    public string? FailsAt { get; set; }

    /// <summary>This file arrives damaged.</summary>
    public string? Damages { get; set; }

    public IEnumerable<string> Names => files?.Keys ?? Enumerable.Empty<string>();

    public IReadOnlyList<OnlineFile>? Files() =>
        files?.Select(file => new OnlineFile(file.Key, file.Value.Length, Convert.ToHexStringLower(SHA256.HashData(file.Value)))).ToList();

    public string ReadText(string name) => Encoding.UTF8.GetString(files![name]);

    public void Create() => files = [];

    public void Upload(string path)
    {
        var name = Path.GetFileName(path);
        if (name == FailsAt)
        {
            throw new InvalidOperationException("GitHub: connection lost");
        }

        var bytes = File.ReadAllBytes(path);
        if (name == Damages)
        {
            bytes[0]++;
        }

        files![name] = bytes;
        Uploaded.Add(name);
    }

    public void Delete(string name) => files!.Remove(name);
}
