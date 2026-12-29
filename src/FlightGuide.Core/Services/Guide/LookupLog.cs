using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Guide;

/// <summary>When each lookup last ran and what went wrong.</summary>
internal sealed class LookupLog
{
    private const int LongestProblemText = 400;
    private const double SlowSeconds = 1;
    private const double TellSlowEverySeconds = 60;

    private readonly SortedDictionary<LookupKind, string> problems = [];
    private readonly Dictionary<LookupKind, double> lastRunSeconds = [];
    private readonly Dictionary<LookupKind, double> toldSlowSeconds = [];

    public bool IsDue(LookupKind kind, double everySeconds, double nowSeconds) =>
        !lastRunSeconds.TryGetValue(kind, out var last) || nowSeconds - last >= everySeconds;

    public void Record(LookupKind kind, Exception? problem, double nowSeconds)
    {
        lastRunSeconds[kind] = nowSeconds;
        problems.Remove(kind);
        if (problem is not null)
        {
            problems[kind] = ProblemText(kind, problem);
        }
    }

    /// <summary>Whether a lookup was so slow that it belongs in the log: once a minute at most, because they run every second.</summary>
    public bool IsSlowToTell(LookupKind kind, double tookSeconds, double nowSeconds)
    {
        if (tookSeconds < SlowSeconds || (toldSlowSeconds.TryGetValue(kind, out var told) && nowSeconds - told < TellSlowEverySeconds))
        {
            return false;
        }

        toldSlowSeconds[kind] = nowSeconds;
        return true;
    }

    /// <summary>A new flight: every lookup is due straight away.</summary>
    public void ForgetLastRuns() => lastRunSeconds.Clear();

    /// <summary>What is wrong with the lookups, or null when every one is fine.</summary>
    public string? Problems() => problems.Count > 0 ? string.Join("; ", problems.Values) : null;

    private static string ProblemText(LookupKind kind, Exception problem)
    {
        var text = $"{kind}: {problem.Message}";
        return text[..Math.Min(text.Length, LongestProblemText)];
    }
}
