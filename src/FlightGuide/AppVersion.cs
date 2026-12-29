using System.Reflection;

namespace FlightGuide;

/// <summary>Which FlightGuide this is, and where it comes from.</summary>
internal static class AppVersion
{
    public const string ProjectPage = "https://github.com/sdenboer/FlightGuide";

    /// <summary>"1.0.0"</summary>
    public static string Number { get; } = NumberAndCommit()[0];

    /// <summary>The source code this version was built from. The licence promises it to everyone who gets the program.</summary>
    public static string SourcePage { get; } = NumberAndCommit() is [_, var commit] ? $"{ProjectPage}/tree/{commit}" : ProjectPage;

    /// <summary>What a web request says about who asks. OpenStreetMap and Wikipedia want to be able to find the maker.</summary>
    public static string UserAgent { get; } = $"FlightGuide/{Number} ({ProjectPage})";

    /// <summary>The build makes "1.0.0+commit" of the version.</summary>
    private static string[] NumberAndCommit() =>
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+');
}
