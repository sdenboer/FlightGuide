namespace FlightGuide.Builds.Wikipedia;

/// <summary>Reads the articles of one language from its four dumps.</summary>
internal sealed class WikipediaReader(Action<string> report)
{
    public static readonly string[] DumpNames = ["geo_tags", "page", "page_props", "langlinks"];

    /// <param name="titleLanguage">An article that also exists in this language gets its title there, and counts as that language's article.</param>
    /// <param name="paths">Where each dump of <see cref="DumpNames"/> is.</param>
    /// <returns>Each article with its key: the same place has the same key in every language.</returns>
    public List<(string Key, WikipediaArticle Article)> Read(string language, string titleLanguage, IReadOnlyDictionary<string, string> paths)
    {
        var locations = ReadLocations(paths["geo_tags"], language);
        if (locations.Count == 0)
        {
            throw new InvalidOperationException($"No {language} locations found: the dump format may have changed. Nothing was replaced.");
        }

        var titles = ReadTitles(paths["page"], language, locations.Keys.ToHashSet());
        var pages = titles.Keys.ToHashSet();
        var properties = ReadProperties(paths["page_props"], language, pages);
        var otherLanguages = ReadOtherLanguages(paths["langlinks"], language, titleLanguage, pages);
        return [.. titles.Select(entry =>
        {
            var (page, (title, length)) = entry;
            var (lat, lon, type) = locations[page];
            var (number, description) = properties.GetValueOrDefault(page);
            var (others, translatedTitle) = otherLanguages.GetValueOrDefault(page);
            var article = new WikipediaArticle
            {
                Title = translatedTitle ?? title, Language = translatedTitle is null ? language : titleLanguage, Lat = lat, Lon = lon,
                Wikidata = number, Type = type, Length = length, Languages = others + 1, Description = description,
            };
            return (Key: number ?? $"{language}:{page}", Article: article);
        })];
    }

    private Dictionary<int, (double Lat, double Lon, string Type)> ReadLocations(string path, string language)
    {
        var locations = new Dictionary<int, (double Lat, double Lon, string Type)>();
        Scan(path, $"{language}: reading article locations", WikipediaTables.Locations, found =>
        {
            foreach (var (page, lat, lon, type) in found)
            {
                locations[page] = (lat, lon, type);
            }
        });
        return locations;
    }

    private Dictionary<int, (string Title, int Length)> ReadTitles(string path, string language, HashSet<int> pages)
    {
        var titles = new Dictionary<int, (string Title, int Length)>();
        Scan(path, $"{language}: reading article titles", statement => WikipediaTables.Titles(statement, pages), found =>
        {
            foreach (var (page, title) in found)
            {
                titles[page] = title;
            }
        });
        return titles;
    }

    private Dictionary<int, (string? Number, string? Description)> ReadProperties(string path, string language, HashSet<int> pages)
    {
        var properties = new Dictionary<int, (string? Number, string? Description)>();
        Scan(path, $"{language}: reading Wikidata numbers and descriptions", statement => WikipediaTables.PageProperties(statement, pages), found =>
        {
            foreach (var (page, property) in found)
            {
                var known = properties.GetValueOrDefault(page);
                properties[page] = (property.Number ?? known.Number, property.Description ?? known.Description);
            }
        });
        return properties;
    }

    private Dictionary<int, (int Count, string? Title)> ReadOtherLanguages(string path, string language, string titleLanguage, HashSet<int> pages)
    {
        var others = new Dictionary<int, (int Count, string? Title)>();
        Scan(path, $"{language}: reading other languages", statement => WikipediaTables.OtherLanguages(statement, pages, titleLanguage), found =>
        {
            foreach (var (page, (count, title)) in found)
            {
                var known = others.GetValueOrDefault(page);
                others[page] = (known.Count + count, title ?? known.Title);
            }
        });
        return others;
    }

    private void Scan<T>(string path, string what, Func<InsertStatement, T> read, Action<T> merge)
    {
        var progress = new PercentReport(percent => report($"{what} ({percent}%)"));
        DumpScan.Run(path, progress.Update, read, merge);
    }
}
