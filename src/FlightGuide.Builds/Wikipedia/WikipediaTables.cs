using System.Globalization;

namespace FlightGuide.Builds.Wikipedia;

/// <summary>What each Wikipedia dump table gives us. Every reader takes one INSERT statement and returns what it found in it.</summary>
internal static class WikipediaTables
{
    /// <summary>Page id, position and Wikipedia's own type label of every primary location on Earth.</summary>
    public static List<(int Page, double Lat, double Lon, string Type)> Locations(InsertStatement statement)
    {
        var at = Positions(statement, "gt_page_id", "gt_globe", "gt_primary", "gt_lat", "gt_lon", "gt_type");
        var found = new List<(int Page, double Lat, double Lon, string Type)>();
        foreach (var row in MysqlDump.Rows(statement.Values, Wanted(statement, at)))
        {
            if (row[at[1]] != "earth" || row[at[2]] != "1")
            {
                continue;
            }

            if (int.TryParse(row[at[0]], out var page)
                && double.TryParse(row[at[3]], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
                && double.TryParse(row[at[4]], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
            {
                found.Add((page, lat, lon, (row[at[5]] ?? "").Trim().ToLowerInvariant()));
            }
        }

        return found;
    }

    /// <summary>Title and length of the wanted pages that are real articles (not redirects, not other kinds of page).</summary>
    public static Dictionary<int, (string Title, int Length)> Titles(InsertStatement statement, IReadOnlySet<int> pages)
    {
        RequireFirstColumn(statement, "page_id");
        var at = Positions(statement, "page_id", "page_namespace", "page_title", "page_is_redirect", "page_len");
        var found = new Dictionary<int, (string Title, int Length)>();
        foreach (var row in MysqlDump.Rows(statement.Values, Wanted(statement, at), id => IsWanted(id, pages)))
        {
            if (row[at[1]] != "0" || row[at[3]] != "0" || row[at[2]] is not { } title || !int.TryParse(row[at[0]], out var page))
            {
                continue;
            }

            _ = int.TryParse(row[at[4]], out var length);
            found[page] = (title.Replace('_', ' '), length);
        }

        return found;
    }

    /// <summary>The Wikidata number (like Q9920) and the short description (like "Dutch open-air museum") of the wanted pages.</summary>
    public static Dictionary<int, (string? Number, string? Description)> PageProperties(InsertStatement statement, IReadOnlySet<int> pages)
    {
        RequireFirstColumn(statement, "pp_page");
        var at = Positions(statement, "pp_page", "pp_propname", "pp_value");
        var found = new Dictionary<int, (string? Number, string? Description)>();
        foreach (var row in MysqlDump.Rows(statement.Values, Wanted(statement, at), id => IsWanted(id, pages)))
        {
            var property = row[at[1]];
            var value = row[at[2]];
            if (property is not ("wikibase_item" or "wikibase-shortdesc") || string.IsNullOrEmpty(value) || !int.TryParse(row[at[0]], out var page))
            {
                continue;
            }

            var known = found.GetValueOrDefault(page);
            found[page] = property == "wikibase_item" ? (value, known.Description) : (known.Number, value);
        }

        return found;
    }

    /// <summary>
    /// For the wanted pages: how many other Wikipedias have the same article (one link per language), and its title in the
    /// <paramref name="titleLanguage"/> when it has one there.
    /// </summary>
    public static Dictionary<int, (int Count, string? Title)> OtherLanguages(InsertStatement statement, IReadOnlySet<int> pages, string titleLanguage)
    {
        RequireFirstColumn(statement, "ll_from");
        var at = Positions(statement, "ll_from", "ll_lang", "ll_title");
        var found = new Dictionary<int, (int Count, string? Title)>();
        foreach (var row in MysqlDump.Rows(statement.Values, Wanted(statement, at), id => IsWanted(id, pages)))
        {
            if (!int.TryParse(row[at[0]], out var page))
            {
                continue;
            }

            var (count, title) = found.GetValueOrDefault(page);
            if (row[at[1]] == titleLanguage && !string.IsNullOrEmpty(row[at[2]]))
            {
                title = row[at[2]]!.Replace('_', ' ');
            }

            found[page] = (count + 1, title);
        }

        return found;
    }

    private static bool IsWanted(string id, IReadOnlySet<int> pages) => int.TryParse(id, out var page) && pages.Contains(page);

    private static void RequireFirstColumn(InsertStatement statement, string name)
    {
        if (statement.Columns.Count == 0 || statement.Columns[0] != name)
        {
            throw new InvalidOperationException($"Unexpected table layout: the first column should be {name}, not {(statement.Columns.Count == 0 ? "nothing" : statement.Columns[0])}.");
        }
    }

    private static int[] Positions(InsertStatement statement, params string[] names)
    {
        var positions = new int[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            positions[i] = -1;
            for (var column = 0; column < statement.Columns.Count; column++)
            {
                if (statement.Columns[column] == names[i])
                {
                    positions[i] = column;
                }
            }

            if (positions[i] < 0)
            {
                throw new InvalidOperationException($"Unexpected table layout: there is no column {names[i]} in {string.Join(", ", statement.Columns)}.");
            }
        }

        return positions;
    }

    private static bool[] Wanted(InsertStatement statement, int[] positions)
    {
        var wanted = new bool[statement.Columns.Count];
        foreach (var position in positions)
        {
            wanted[position] = true;
        }

        return wanted;
    }
}
