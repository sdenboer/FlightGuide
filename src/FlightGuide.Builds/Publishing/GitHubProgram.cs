using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace FlightGuide.Builds.Publishing;

/// <summary>GitHub's own program gh (https://cli.github.com). It keeps the maintainer's sign-in.</summary>
internal static class GitHubProgram
{
    public static string Repository { get; } = new Uri(AppVersion.ProjectPage).AbsolutePath.Trim('/');

    public static string RunOrThrow(params string[] arguments)
    {
        var (exitCode, output, problem) = Run(arguments);
        ThrowIfFailed(exitCode, problem);
        return output;
    }

    public static void ThrowIfFailed(int exitCode, string problem)
    {
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"GitHub: {problem.Trim()}");
        }
    }

    public static (int ExitCode, string Output, string Problem) Run(params string[] arguments)
    {
        var start = new ProcessStartInfo("gh", arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        start.Environment["GH_PROMPT_DISABLED"] = "1";
        try
        {
            using var gh = Process.Start(start)!;
            var problem = gh.StandardError.ReadToEndAsync();
            var output = gh.StandardOutput.ReadToEnd();
            gh.WaitForExit();
            return (gh.ExitCode, output, problem.GetAwaiter().GetResult());
        }
        catch (Win32Exception notFound)
        {
            throw new InvalidOperationException("GitHub's program gh is not installed. See the README of the update app.", notFound);
        }
    }
}
