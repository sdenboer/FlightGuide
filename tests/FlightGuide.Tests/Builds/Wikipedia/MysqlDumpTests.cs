using FlightGuide.Builds.Wikipedia;

namespace FlightGuide.Tests.Builds.Wikipedia;

public sealed class MysqlDumpTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-dump-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void A_statement_has_the_columns_of_the_table_and_its_rows()
    {
        var path = Path.Combine(folder, "t.sql.gz");
        DumpFiles.Write(path, "page", ["page_id", "page_title"], "(1,'A')", "(2,'B')");

        var statement = MysqlDump.Statements(path).Single();

        Assert.Equal(["page_id", "page_title"], statement.Columns);
        Assert.Equal("(1,'A'),(2,'B')", statement.Values);
    }

    [Fact]
    public void A_statement_may_name_its_columns()
    {
        var path = Path.Combine(folder, "t.sql.gz");
        using (var file = File.Create(path))
        using (var gzip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Compress))
        {
            gzip.Write("INSERT INTO `t` (`a`,`b`) VALUES (1,2);\n"u8);
        }

        var statement = MysqlDump.Statements(path).Single();

        Assert.Equal(["a", "b"], statement.Columns);
        Assert.Equal("(1,2)", statement.Values);
    }

    [Fact]
    public void A_statement_may_start_its_rows_on_the_line_after_VALUES()
    {
        var path = Path.Combine(folder, "t.sql.gz");
        using (var file = File.Create(path))
        using (var gzip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Compress))
        {
            gzip.Write("CREATE TABLE `t` (\n  `a` int,\n  `b` int\n);\nINSERT INTO `t` VALUES\n(1,2),(3,4);\nINSERT INTO `t` VALUES\n(5,6);\n"u8);
        }

        var statements = MysqlDump.Statements(path).ToList();

        Assert.Equal(["(1,2),(3,4)", "(5,6)"], statements.Select(statement => statement.Values));
        Assert.Equal(["a", "b"], statements[0].Columns);
    }

    [Fact]
    public void Rows_have_text_numbers_nulls_and_escapes()
    {
        var rows = MysqlDump.Rows("(1,'a b',NULL,2.5),(2,'it\\'s, (odd)\\n',7,'x')", [true, true, true, true]).ToList();

        Assert.Equal(["1", "a b", null, "2.5"], rows[0].AsEnumerable());
        Assert.Equal(["2", "it's, (odd)\n", "7", "x"], rows[1].AsEnumerable());
    }

    [Fact]
    public void Columns_that_are_not_wanted_stay_empty()
    {
        var rows = MysqlDump.Rows("(1,'a b',3)", [true, false, true]).ToList();

        Assert.Equal(["1", null, "3"], rows.Single().AsEnumerable());
    }

    [Fact]
    public void A_row_the_first_column_refuses_is_skipped()
    {
        var rows = MysqlDump.Rows("(1,'one, (1)',3),(2,'two',4),(3,'three',5)", [false, true, true], id => id != "2").ToList();

        Assert.Equal(2, rows.Count);
        Assert.Equal(["1", "one, (1)", "3"], rows[0].AsEnumerable());                // the first column is read for the filter
        Assert.Equal(["3", "three", "5"], rows[1].AsEnumerable());
    }
}
