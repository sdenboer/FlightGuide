using FlightGuide.Builds.Publishing;
using FlightGuide.Data;

namespace FlightGuide.Builds;

/// <summary>
/// The update app: it makes the data files in data\, and gets them ready for GitHub. With a command ("map") it does that and
/// stops; without one it shows a menu.
/// </summary>
internal static class Program
{
    private static int Main(string[] arguments)
    {
        var folders = AppFolders.Find();
        var builder = new DataBuilder(folders, FilterCatalogFile.Load().MapFilters, FameFile.Load());
        var commands = new BuildCommands(folders, builder, new DataPublisher(folders, new GitHubFiles(folders), new GitHubRelease()), Confirm);
        var exitCode = arguments.Length > 0 ? commands.Run(arguments[0], arguments.ElementAtOrDefault(1)) : ShowMenu(commands);
        Environment.Exit(exitCode);                 // also ends anything a build left running, so the command returns when it is done
        return exitCode;
    }

    private static bool Confirm(string question)
    {
        Console.Write($"{question} (y/n) ");
        return Console.ReadLine()?.Trim().ToLowerInvariant() == "y";
    }

    private static int ShowMenu(BuildCommands commands)
    {
        while (true)
        {
            Console.WriteLine();
            foreach (var (name, what) in BuildCommands.All)
            {
                Console.WriteLine($"  {name,-8} {what}");
            }

            Console.Write("Which one (Enter to stop)? ");
            var typed = (Console.ReadLine() ?? "").Split(' ', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (typed.Length == 0)
            {
                return 0;
            }

            commands.Run(typed[0], typed.ElementAtOrDefault(1));
        }
    }
}
