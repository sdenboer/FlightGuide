using System.Text;
using FlightGuide.Builds.Publishing;
using FlightGuide.Data;

namespace FlightGuide.Builds;

/// <summary>
/// The update app: it makes the data files in data\, gets them ready for GitHub, and signs releases. With a command ("map") it does that and
/// stops; without one it shows a menu.
/// </summary>
internal static class Program
{
    private static int Main(string[] arguments)
    {
        var folders = AppFolders.Find();
        var builder = new DataBuilder(folders, FilterCatalogFile.Load().MapFilters, FameFile.Load());
        var commands = new BuildCommands(
            folders, builder, new DataPublisher(folders, new GitHubFiles(folders), new GitHubRelease()), new ReleaseSigning(folders, AskPassword), Confirm);
        var exitCode = arguments.Length > 0 ? commands.Run(arguments[0], arguments.ElementAtOrDefault(1)) : ShowMenu(commands);
        Environment.Exit(exitCode);                 // also ends anything a build left running, so the command returns when it is done
        return exitCode;
    }

    private static bool Confirm(string question)
    {
        Console.Write($"{question} (y/n) ");
        return Console.ReadLine()?.Trim().ToLowerInvariant() == "y";
    }

    /// <summary>What is typed does not show on the screen.</summary>
    private static string AskPassword(string question)
    {
        Console.Write(question);
        var typed = new StringBuilder();
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } pressed)
        {
            if (pressed.Key != ConsoleKey.Backspace)
            {
                typed.Append(pressed.KeyChar);
            }
            else if (typed.Length > 0)
            {
                typed.Length--;
            }
        }

        Console.WriteLine();
        return typed.ToString();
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
