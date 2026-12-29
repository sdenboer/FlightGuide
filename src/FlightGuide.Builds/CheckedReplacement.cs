namespace FlightGuide.Builds;

/// <summary>Puts a newly built data file in place of the old one, but not when a lot is missing from it: then something went wrong.</summary>
internal static class CheckedReplacement
{
    private const double MostLost = 0.10;

    /// <summary>With fewer than this, a few places more or less are already a big part.</summary>
    private const int FewestToJudge = 100;

    /// <param name="countsOf">How much there is in a data file of this kind (<see cref="DataCounts"/>).</param>
    public static void Replace(string newFile, string target, Func<string, IReadOnlyDictionary<string, long>> countsOf, Action<string> report)
    {
        if (File.Exists(target))
        {
            Compare(countsOf(target), countsOf(newFile), target, report);
        }

        FileSwap.Replace(newFile, target);
    }

    /// <summary>What the new file does not count at all is no loss: a filter that was taken away.</summary>
    private static void Compare(
        IReadOnlyDictionary<string, long> before, IReadOnlyDictionary<string, long> now, string target, Action<string> report)
    {
        var lost = new List<string>();
        foreach (var (what, count) in now)
        {
            var had = before.GetValueOrDefault(what);
            var line = $"{what}: {count:N0}, was {had:N0}";
            report("  " + line);
            if (had >= FewestToJudge && count < had * (1 - MostLost))
            {
                lost.Add(line);
            }
        }

        if (lost.Count > 0)
        {
            throw new InvalidOperationException(
                $"A lot is missing from the new file, so the old one stays ({string.Join("; ", lost)}). If this is right, delete {target} and build again.");
        }
    }
}
