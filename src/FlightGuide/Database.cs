using System.Globalization;
using Microsoft.Data.Sqlite;

namespace FlightGuide;

/// <summary>The few things FlightGuide does with its SQLite files, whoever uses them.</summary>
internal static class Database
{
    private const int BusyTimeoutSeconds = 60;

    public static SqliteConnection OpenToRead(string path) => Open(path, SqliteOpenMode.ReadOnly);

    /// <summary>To change a file that is there.</summary>
    public static SqliteConnection OpenToChange(string path) => Open(path, SqliteOpenMode.ReadWrite);

    public static SqliteConnection OpenOrCreate(string path) => Open(path, SqliteOpenMode.ReadWriteCreate);

    /// <summary>A new file, in place of one that is there. Fast to fill, but not safe in a crash: only for a file that is not in use yet.</summary>
    public static SqliteConnection CreateNew(string path)
    {
        File.Delete(path);
        var db = OpenOrCreate(path);
        db.Run("PRAGMA journal_mode = OFF");
        db.Run("PRAGMA synchronous = OFF");
        return db;
    }

    public static void Run(this SqliteConnection db, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(db, sql, parameters);
        command.ExecuteNonQuery();
    }

    /// <summary>The rows of the answer, each made into a <typeparamref name="T"/>.</summary>
    public static List<T> Query<T>(this SqliteConnection db, string sql, Func<SqliteDataReader, T> read, params IEnumerable<(string Name, object? Value)> parameters)
    {
        using var command = Command(db, sql, parameters);
        using var row = command.ExecuteReader();
        var rows = new List<T>();
        while (row.Read())
        {
            rows.Add(read(row));
        }

        return rows;
    }

    public static bool HasTable(this SqliteConnection db, string table) =>
        db.Query("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = $table", _ => true, ("$table", table)).Count > 0;

    public static HashSet<string> ColumnsOf(this SqliteConnection db, string table) =>
        [.. db.Query($"PRAGMA table_info({table})", row => row.GetString(1))];

    /// <summary>The info table: a few facts about the file itself, such as when it was built.</summary>
    public static void SaveInfo(this SqliteConnection db, string key, string value)
    {
        db.Run("CREATE TABLE IF NOT EXISTS info (key TEXT PRIMARY KEY, value TEXT)");
        db.Run("INSERT OR REPLACE INTO info VALUES ($key, $value)", ("$key", key), ("$value", value));
    }

    public static Dictionary<string, string> ReadInfo(this SqliteConnection db) =>
        db.Query("SELECT key, value FROM info", row => (Key: row.GetString(0), Value: row.GetString(1))).ToDictionary(row => row.Key, row => row.Value);

    /// <summary>The time now, as the info table has it.</summary>
    public static string NowText() => DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public static string? TextOrNull(this SqliteDataReader row, int column) => row.IsDBNull(column) ? null : row.GetString(column);

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var settings = new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false, DefaultTimeout = BusyTimeoutSeconds };
        var db = new SqliteConnection(settings.ToString());
        try
        {
            db.Open();
            return db;
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    /// <summary>A command takes part in the transaction that is open on its connection.</summary>
    private static SqliteCommand Command(SqliteConnection db, string sql, IEnumerable<(string Name, object? Value)> parameters)
    {
        var command = db.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}
