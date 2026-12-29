using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace FlightGuide;

/// <summary>
/// A statement that runs for many rows, with other values each time: much faster than a new one for every row. Make it after the
/// transaction has begun, so it takes part in it.
/// </summary>
internal sealed partial class RepeatedStatement : IDisposable
{
    private readonly SqliteCommand command;

    /// <param name="sql">With a $name for each value.</param>
    public RepeatedStatement(SqliteConnection db, string sql)
    {
        command = db.CreateCommand();
        command.CommandText = sql;
        foreach (Match name in ParameterName().Matches(sql))
        {
            command.Parameters.Add(new SqliteParameter { ParameterName = name.Value });
        }
    }

    /// <summary>Runs it with these values, in the order the names have in the statement.</summary>
    public void Run(params ReadOnlySpan<object?> values)
    {
        if (values.Length != command.Parameters.Count)
        {
            throw new ArgumentException($"The statement has {command.Parameters.Count} values, but got {values.Length}.");
        }

        for (var i = 0; i < values.Length; i++)
        {
            command.Parameters[i].Value = values[i] ?? DBNull.Value;
        }

        command.ExecuteNonQuery();
    }

    public void Dispose() => command.Dispose();

    [GeneratedRegex(@"\$\w+")]
    private static partial Regex ParameterName();
}
