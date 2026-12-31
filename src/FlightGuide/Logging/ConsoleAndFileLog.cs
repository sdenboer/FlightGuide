using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Logging;

/// <summary>
/// The log in the console window and in a file that starts over at 5 MB. The full one is kept as ".old", in place of the one before.
/// Without debug mode the file only gets failures.
/// </summary>
/// <param name="settings">Null as long as they are not read yet.</param>
/// <param name="header">What comes first each time the log starts: which version this is, on what PC.</param>
internal sealed class ConsoleAndFileLog(string filePath, Func<GuideSettings?> settings, Func<IReadOnlyList<string>> header) : ILogSink
{
    private const long FileStartsOverAtBytes = 5_000_000;

    private readonly Lock gate = new();
    private volatile bool hasHeader;
    private volatile bool hasFailureHeader;

    private bool WantsDetail => settings() is { DebugMode: true };

    public void Write(string line)
    {
        Console.WriteLine(line);
        WriteDetail(line);
    }

    public void WriteDetail(string line)
    {
        if (!WantsDetail)
        {
            hasHeader = false;
            return;
        }

        if (!hasHeader)
        {
            hasHeader = true;
            WriteToFile(header());                 // not inside the lock: it asks for the settings, and saving settings writes in this log
        }

        WriteToFile([line]);
    }

    public void WriteFailure(string line)
    {
        if (WantsDetail)
        {
            WriteDetail(line);
            return;
        }

        if (!hasFailureHeader)
        {
            hasFailureHeader = true;
            WriteToFile(header());
        }

        WriteToFile([line]);
    }

    public void WriteConversation(string line)
    {
        if (settings() is { DebugConversation: true })
        {
            WriteDetail(line);
        }
    }

    private void WriteToFile(IReadOnlyList<string> lines)
    {
        lock (gate)
        {
            try
            {
                var file = new FileInfo(filePath);
                if (file.Exists && file.Length > FileStartsOverAtBytes)
                {
                    file.MoveTo(Path.ChangeExtension(filePath, ".old"), overwrite: true);
                }

                File.AppendAllLines(filePath, lines.Select(line => $"{DateTime.Now:yyyy-MM-dd} {line}"));
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                // A log that cannot be written must not stop the flight.
            }
        }
    }
}
