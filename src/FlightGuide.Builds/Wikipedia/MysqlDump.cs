using System.IO.Compression;
using System.Text;

namespace FlightGuide.Builds.Wikipedia;

/// <summary>One INSERT statement of a MySQL dump: the table's columns, and the text of its rows (everything after VALUES).</summary>
internal sealed record InsertStatement(IReadOnlyList<string> Columns, string Values);

/// <summary>Reads the .sql.gz database dumps that Wikimedia publishes.</summary>
internal static class MysqlDump
{
    /// <summary>
    /// Every INSERT statement of a dump, with the table's columns. A statement may start with "INSERT INTO `t` VALUES" on one line and
    /// have its rows on the lines after it, up to the closing ;. <paramref name="progress"/> gets how far the file is read (0 to 1).
    /// </summary>
    public static IEnumerable<InsertStatement> Statements(string path, Action<double>? progress = null)
    {
        using var file = File.OpenRead(path);
        using var reader = new StreamReader(new GZipStream(file, CompressionMode.Decompress), Encoding.UTF8);
        var columns = new List<string>();
        var lines = 0;
        while (reader.ReadLine() is { } line)
        {
            if (++lines % 20 == 0)
            {
                progress?.Invoke((double)file.Position / Math.Max(1, file.Length));
            }

            if (line.StartsWith("  `", StringComparison.Ordinal))
            {
                columns.Add(line.Split('`')[1]);
                continue;
            }

            if (!line.StartsWith("INSERT INTO", StringComparison.Ordinal))
            {
                continue;
            }

            var head = line;
            while (!head.Contains("VALUES", StringComparison.Ordinal) && reader.ReadLine() is { } more)
            {
                head += more;
            }

            var valuesAt = head.IndexOf("VALUES", StringComparison.Ordinal);
            if (valuesAt < 0)
            {
                yield break;
            }

            // INSERT INTO `t` VALUES (...)  or  INSERT INTO `t` (`a`,`b`) VALUES (...)
            var listed = head[..valuesAt].Split('`').Where((_, index) => index % 2 == 1).Skip(1).ToList();
            var values = new StringBuilder(head[(valuesAt + "VALUES".Length)..].Trim());
            while (values.Length == 0 || values[values.Length - 1] != ';')
            {
                if (reader.ReadLine() is not { } next)
                {
                    break;
                }

                values.Append(next.Trim());
                progress?.Invoke((double)file.Position / Math.Max(1, file.Length));
            }

            yield return new InsertStatement(listed.Count > 0 ? listed : columns, values.ToString().TrimEnd(';'));
        }
    }

    /// <summary>
    /// The rows of an INSERT statement. Only the columns marked in <paramref name="wanted"/> are read as text, the others stay null.
    /// With <paramref name="firstColumnFilter"/> the first column is read first and a row it refuses is skipped without reading the rest.
    /// </summary>
    public static IEnumerable<string?[]> Rows(string values, bool[] wanted, Func<string, bool>? firstColumnFilter = null)
    {
        var at = 0;
        while (at < values.Length)
        {
            if (values[at++] != '(')
            {
                continue;
            }

            var row = new string?[wanted.Length];
            var keep = true;
            for (var column = 0; ; column++)
            {
                var isKey = column == 0 && firstColumnFilter is not null;
                var read = isKey || (keep && column < wanted.Length && wanted[column]);
                var (text, next) = Field(values, at, read);
                if (read && column < wanted.Length)
                {
                    row[column] = text;
                }

                if (isKey)
                {
                    keep = text is not null && firstColumnFilter!(text);
                }

                at = next + 1;
                if (values[next] == ')')
                {
                    break;
                }
            }

            if (keep)
            {
                yield return row;
            }
        }
    }

    /// <summary>One value of a row, starting at <paramref name="start"/>: its text (null for NULL or when not read) and where it ends (at the , or ) after it).</summary>
    private static (string? Text, int End) Field(string values, int start, bool read)
    {
        if (values[start] == '\'')
        {
            var at = start + 1;
            var escaped = false;
            while (values[at] != '\'')
            {
                if (values[at] == '\\')
                {
                    escaped = true;
                    at++;
                }

                at++;
            }

            var inside = values.AsSpan(start + 1, at - start - 1);
            return (read ? (escaped ? Unescape(inside) : inside.ToString()) : null, at + 1);
        }

        var end = start;
        while (values[end] is not ',' and not ')')
        {
            end++;
        }

        var token = values.AsSpan(start, end - start);
        return (read && !token.SequenceEqual("NULL") ? token.ToString() : null, end);
    }

    private static string Unescape(ReadOnlySpan<char> text)
    {
        var result = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\\' || i == text.Length - 1)
            {
                result.Append(text[i]);
                continue;
            }

            i++;
            result.Append(text[i] switch { '0' => '\0', 'n' => '\n', 'r' => '\r', 't' => '\t', 'Z' => '\x1a', var other => other });
        }

        return result.ToString();
    }
}
