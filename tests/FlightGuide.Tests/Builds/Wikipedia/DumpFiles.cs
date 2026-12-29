using System.IO.Compression;
using System.Text;

namespace FlightGuide.Tests.Builds.Wikipedia;

/// <summary>Small made-up .sql.gz dumps in the layout Wikimedia uses.</summary>
internal static class DumpFiles
{
    /// <summary>rows: the text of each row, like "(1,10,'earth')".</summary>
    public static void Write(string path, string table, string[] columns, params string[] rows)
    {
        var text = new StringBuilder();
        text.AppendLine("-- MySQL dump");
        text.AppendLine($"CREATE TABLE `{table}` (");
        foreach (var column in columns)
        {
            text.AppendLine($"  `{column}` int(10) NOT NULL,");
        }

        text.AppendLine($"  PRIMARY KEY (`{columns[0]}`)");
        text.AppendLine(") ENGINE=InnoDB;");
        if (rows.Length > 0)
        {
            text.AppendLine($"INSERT INTO `{table}` VALUES {string.Join(",", rows)};");
        }

        using var file = File.Create(path);
        using var gzip = new GZipStream(file, CompressionMode.Compress);
        gzip.Write(Encoding.UTF8.GetBytes(text.ToString()));
    }
}
