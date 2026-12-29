using System.Collections.Concurrent;

namespace FlightGuide.Builds.Wikipedia;

/// <summary>Reads a dump on several cores: every INSERT statement is decoded by whichever core is free.</summary>
internal static class DumpScan
{
    /// <summary>
    /// <paramref name="read"/> decodes one statement (on any core), <paramref name="merge"/> adds what it found to the
    /// result, one statement at a time.
    /// </summary>
    public static void Run<T>(string path, Action<double>? progress, Func<InsertStatement, T> read, Action<T> merge)
    {
        var gate = new Lock();
        var statements = Partitioner.Create(MysqlDump.Statements(path, progress), EnumerablePartitionerOptions.NoBuffering);
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 8) };
        Parallel.ForEach(statements, options, statement =>
        {
            var found = read(statement);
            lock (gate)
            {
                merge(found);
            }
        });
    }
}
