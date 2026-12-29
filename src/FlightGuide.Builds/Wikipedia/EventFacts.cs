namespace FlightGuide.Builds.Wikipedia;

/// <summary>
/// What was found: per Wikidata number every type the item is, including all the types those are a subtype of, and the year it
/// happened; and how many requests failed after all their tries.
/// </summary>
internal sealed record EventFactsFound(IReadOnlyDictionary<string, IReadOnlySet<string>> Types, IReadOnlyDictionary<string, int> Years, int FailedRequests);

/// <summary>
/// What Wikidata says about events: their types ("instance of"), with every broader type above them ("aircraft crash" is an
/// "aviation accident" is an "accident"), and the year they happened. Which type belongs in which tour is not decided here: that is
/// in the filter catalog, so it can change without a new build. When Wikidata cannot be reached the events just have no types.
/// </summary>
internal sealed class EventFacts(WikidataClient wikidata, Action<string> report)
{
    private int failedRequests;

    public async Task<EventFactsFound> OfAsync(IEnumerable<string> wikidataNumbers, CancellationToken cancel)
    {
        failedRequests = 0;
        var ownTypes = new Dictionary<string, HashSet<string>>();
        var years = new Dictionary<string, int>();
        await AskAsync("types", wikidataNumbers.Where(WikidataClient.IsNumber).Distinct(), TypesQuestion, row => ReadEvent(row, ownTypes, years), cancel);

        // Far fewer than the events: many events share a type.
        var broaderTypes = new Dictionary<string, HashSet<string>>();
        var types = ownTypes.Values.SelectMany(set => set).Distinct().Order(StringComparer.Ordinal);
        await AskAsync("broader types", types, BroaderQuestion, row => AddWhenBothKnown(broaderTypes, NumberIn(row, "type"), NumberIn(row, "parent")), cancel);

        report("Wikidata: done");
        return new EventFactsFound(ownTypes.ToDictionary(entry => entry.Key, entry => WithBroader(entry.Value, broaderTypes)), years, failedRequests);
    }

    private async Task AskAsync(
        string what, IEnumerable<string> numbers, Func<IEnumerable<string>, string> question, Action<Dictionary<string, string>> readRow, CancellationToken cancel)
    {
        var batches = numbers.Chunk(WikidataClient.BatchSize).ToList();
        for (var i = 0; i < batches.Count; i++)
        {
            report($"Wikidata: {what}, {i} of {batches.Count} requests");
            var rows = await wikidata.AskAsync(question(batches[i]), cancel);
            if (rows is null)
            {
                failedRequests++;
                continue;
            }

            rows.ForEach(readRow);
            await wikidata.RestAsync(cancel);
        }
    }

    /// <summary>Instance of (P31); point in time (P585), or else start time (P580).</summary>
    private static string TypesQuestion(IEnumerable<string> batch) =>
        "SELECT ?item ?type ?when WHERE { VALUES ?item { " + WikidataClient.Values(batch) + " }"
        + " OPTIONAL { ?item wdt:P31 ?type . } OPTIONAL { ?item wdt:P585|wdt:P580 ?when . } }";

    /// <summary>Every type that a type is a subclass of (P279), however many steps up.</summary>
    private static string BroaderQuestion(IEnumerable<string> batch) =>
        "SELECT ?type ?parent WHERE { VALUES ?type { " + WikidataClient.Values(batch) + " } ?type wdt:P279+ ?parent . }";

    /// <summary>An event has a row for each of its types and dates; the earliest date counts.</summary>
    private static void ReadEvent(Dictionary<string, string> row, Dictionary<string, HashSet<string>> ownTypes, Dictionary<string, int> years)
    {
        var item = NumberIn(row, "item");
        AddWhenBothKnown(ownTypes, item, NumberIn(row, "type"));
        if (item.Length > 0 && WikidataClient.YearOf(row.GetValueOrDefault("when")) is { } year)
        {
            years[item] = Math.Min(year, years.GetValueOrDefault(item, year));
        }
    }

    private static string NumberIn(Dictionary<string, string> row, string name) => WikidataClient.NumberOf(row.GetValueOrDefault(name));

    private static void AddWhenBothKnown(Dictionary<string, HashSet<string>> sets, string key, string value)
    {
        if (key.Length == 0 || value.Length == 0)
        {
            return;
        }

        if (!sets.TryGetValue(key, out var set))
        {
            sets[key] = set = [];
        }

        set.Add(value);
    }

    private static IReadOnlySet<string> WithBroader(IEnumerable<string> types, Dictionary<string, HashSet<string>> broaderTypes) =>
        types.SelectMany(type => broaderTypes.GetValueOrDefault(type, []).Append(type)).ToHashSet();
}
