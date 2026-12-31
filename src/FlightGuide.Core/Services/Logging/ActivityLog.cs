using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Core.Services.Logging;

/// <summary>Keeps the latest lines for the page and passes every line on to the console and the log file.</summary>
public sealed class ActivityLog(IClock clock, ILogSink writer)
{
    /// <summary>In front of detail and conversation in the log file, and of nothing else.</summary>
    public const string DetailIndent = "  ";

    private const int LinesKept = 200;
    private const int LongestDetail = 8000;

    /// <summary>Something that fails every second is written once, and after that once in this time with how often it failed.</summary>
    private static readonly TimeSpan SameFailureAgainAfter = TimeSpan.FromMinutes(1);

    private readonly Lock gate = new();
    private readonly Queue<string> lines = new();
    private readonly Dictionary<string, LoggedFailure> failures = [];

    public void Write(string text)
    {
        var line = LineOf(text);
        KeepForThePage(line);
        writer.Write(line);
    }

    /// <summary>What the guide says, when the page has to show it because there is no voice. In the file it is conversation.</summary>
    public void WriteConversation(string text)
    {
        KeepForThePage(LineOf(text));
        Conversation(text);
    }

    /// <summary>Extra detail that only goes to the log file (in debug mode), not to the page. For what is said there is <see cref="Conversation"/>.</summary>
    public void Detail(string text) => writer.WriteDetail(DetailLineOf(text));

    /// <summary>What the pilot or the guide says, or what follows from it: only in the log file, when "Debug conversation" is on.</summary>
    public void Conversation(string text) => writer.WriteConversation(DetailLineOf(text));

    /// <summary>The whole error, with its place in the code. Always in the log file, not on the page.</summary>
    public void Failure(string what, Exception problem) => Failure(what, $"{problem.GetType().Name}: {problem.Message}", problem.ToString());

    public void Failure(string what, string problem) => Failure(what, problem, problem);

    /// <param name="problem">Tells whether it is the same failure again. The place in the code cannot: .NET leaves steps out of it once it has made the code faster.</param>
    private void Failure(string what, string problem, string wholeProblem)
    {
        if (FailureText(what, problem, wholeProblem) is { } text)
        {
            writer.WriteFailure(LineOf(Shortened(text)));
        }
    }

    /// <summary>The latest lines, newest first.</summary>
    public IReadOnlyList<string> Recent(int count)
    {
        lock (gate)
        {
            return lines.Reverse().Take(count).ToList();
        }
    }

    private string LineOf(string text) => $"[{clock.Now:HH:mm:ss}] {text}";

    /// <summary>With <see cref="DetailIndent"/>, so a problem report can leave out what is private.</summary>
    private string DetailLineOf(string text) => LineOf(DetailIndent + Shortened(text));

    private static string Shortened(string text) => text.Length > LongestDetail ? text[..LongestDetail] + "…" : text;

    private void KeepForThePage(string line)
    {
        lock (gate)
        {
            lines.Enqueue(line);
            if (lines.Count > LinesKept)
            {
                lines.Dequeue();
            }
        }
    }

    /// <summary>Null when the same failure was written a moment ago.</summary>
    private string? FailureText(string what, string problem, string wholeProblem)
    {
        var now = clock.Now;
        lock (gate)
        {
            if (!failures.TryGetValue(what, out var last) || last.Problem != problem)
            {
                failures[what] = new LoggedFailure(problem, now, TimesSince: 0);
                return $"{what} failed: {wholeProblem}";
            }

            var times = last.TimesSince + 1;
            if (now - last.LoggedAt < SameFailureAgainAfter)
            {
                failures[what] = last with { TimesSince = times };
                return null;
            }

            failures[what] = new LoggedFailure(problem, now, TimesSince: 0);
            return $"{what} failed in the same way, {times} time(s) since {last.LoggedAt:HH:mm:ss}";
        }
    }

    private sealed record LoggedFailure(string Problem, DateTimeOffset LoggedAt, int TimesSince);
}
