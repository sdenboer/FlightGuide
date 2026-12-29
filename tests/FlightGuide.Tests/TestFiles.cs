using System.Text.Json;

namespace FlightGuide.Tests;

/// <summary>Finds the fixture and golden files next to the tests.</summary>
internal static class TestFiles
{
    public static string Fixture(string name) => Fixture("", name);

    public static string Fixture(string folder, string name) => Path.Combine(TestsFolder(), "fixtures", folder, name);

    /// <summary>The places a fixture folder hides, from its hidden-places.json.</summary>
    public static IReadOnlyList<string> HiddenPlaces(string folder)
    {
        var path = Fixture(folder, "hidden-places.json");
        return File.Exists(path) ? JsonSerializer.Deserialize<List<string>>(File.ReadAllText(path))! : [];
    }

    /// <summary>A file or folder of the repository, from its root on.</summary>
    public static string Repository(params string[] path) => Path.GetFullPath(Path.Combine([TestsFolder(), "..", "..", .. path]));

    /// <summary>A file or folder of the source, from src\ on.</summary>
    public static string Source(params string[] path) => Repository(["src", .. path]);

    public static string Golden(string name) => Path.Combine(TestsFolder(), "golden", name);

    /// <summary>The golden steps of one flight: one JSON object per line.</summary>
    public static IEnumerable<JsonElement> GoldenSteps(string name)
    {
        return File.ReadLines(Golden(name))
            .Where(line => line.Length > 0)
            .Select(line => JsonDocument.Parse(line).RootElement);
    }

    private static string TestsFolder([System.Runtime.CompilerServices.CallerFilePath] string thisFile = "")
    {
        return Path.GetDirectoryName(thisFile)!;
    }
}
