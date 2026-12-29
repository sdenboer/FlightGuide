using System.Globalization;
using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace FlightGuide.Builds.Fame;

/// <summary>What Wikidata says an article is: its own kinds, how many people live there (0: not known) and whether it is World Heritage.</summary>
internal sealed record WikidataItem(IReadOnlyList<string> Kinds, long Population, bool WorldHeritage);

/// <summary>
/// Every answer Wikidata gave, in downloads\wikidata-facts.sqlite. Each answered request is saved straight away, so a build that
/// stopped carries on where it was, and a build with other numbers or newer page views only asks what it does not know yet.
/// </summary>
internal sealed class WikidataFactsFile(WikidataClient wikidata, string path, string worldHeritage, Action<string> report)
{
    private const int GiveUpAfterFailuresInARow = 5;
    private const int ReportEvery = 20;

    private const string ShippedName = "FlightGuide.Builds.wikidata-facts.sqlite.gz";

    /// <summary>
    /// The answers that come with FlightGuide (Wikidata, CC0, asked 2026-12-23), so a first build only asks about places added since.
    /// </summary>
    public static Stream Shipped() => typeof(WikidataFactsFile).Assembly.GetManifestResourceStream(ShippedName)!;

    /// <summary>Puts the shipped answers at <paramref name="path"/> when there is no file yet; a file that is there is kept.</summary>
    public static void StartFrom(Stream packed, string path)
    {
        using (packed)
        {
            if (File.Exists(path))
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var part = path + ".part";
            using (var unpacked = new GZipStream(packed, CompressionMode.Decompress))
            using (var file = File.Create(part))
            {
                unpacked.CopyTo(file);
            }

            File.Move(part, path);
        }
    }

    /// <summary>The facts of these items. Missing: how many requests got no answer after all their tries.</summary>
    public async Task<(IReadOnlyDictionary<string, WikidataItem> Items, int Missing)> ItemsAsync(IReadOnlyCollection<string> numbers, CancellationToken cancel)
    {
        using var db = Open();
        var known = db.Query(
                "SELECT wikidata, kinds, population, heritage FROM items",
                row => (Number: row.GetString(0), Item: new WikidataItem(Split(row.GetString(1)), row.GetInt64(2), row.GetInt64(3) != 0)))
            .ToDictionary(row => row.Number, row => row.Item);
        var missing = await AskAsync(
            numbers.Where(number => !known.ContainsKey(number)).ToList(), "articles",
            batch => "SELECT ?item ?p ?value WHERE { VALUES ?item { " + WikidataClient.Values(batch) + " }"
                     + " VALUES ?p { wdt:P31 wdt:P1082 wdt:P1435 } ?item ?p ?value }",
            (batch, rows) =>
            {
                var ofItem = rows.ToLookup(row => WikidataClient.NumberOf(row.GetValueOrDefault("item")));
                using var transaction = db.BeginTransaction();
                using var insert = new RepeatedStatement(db, "INSERT OR REPLACE INTO items VALUES ($number, $kinds, $population, $heritage)");
                foreach (var number in batch)
                {
                    var item = ItemOf(ofItem[number]);
                    known[number] = item;
                    insert.Run(number, string.Join(' ', item.Kinds), item.Population, item.WorldHeritage ? 1 : 0);
                }

                transaction.Commit();
            },
            cancel);
        return (known, missing);
    }

    /// <summary>
    /// The kinds one step above each kind, for these kinds and all the kinds above them, at most <paramref name="steps"/> up. One level
    /// at a time: asked for all levels at once, Wikidata does not say which of them is the nearest.
    /// </summary>
    public async Task<(IReadOnlyDictionary<string, IReadOnlyList<string>> Parents, int Missing)> ParentsAsync(
        IEnumerable<string> kinds, int steps, CancellationToken cancel)
    {
        using var db = Open();
        var known = db.Query("SELECT kind, parents FROM parents", row => (Kind: row.GetString(0), Parents: Split(row.GetString(1))))
            .ToDictionary(row => row.Kind, IReadOnlyList<string> (row) => row.Parents);
        var missing = 0;
        var seen = kinds.ToHashSet();
        var level = seen.ToList();
        for (var step = 1; step <= steps && level.Count > 0; step++)
        {
            missing += await AskAsync(
                level.Where(kind => !known.ContainsKey(kind)).ToList(), $"kinds, step {step} up",
                batch => "SELECT ?item ?value WHERE { VALUES ?item { " + WikidataClient.Values(batch) + " } ?item wdt:P279 ?value }",
                (batch, rows) =>
                {
                    var ofKind = rows.ToLookup(row => WikidataClient.NumberOf(row.GetValueOrDefault("item")), row => WikidataClient.NumberOf(row.GetValueOrDefault("value")));
                    using var transaction = db.BeginTransaction();
                    using var insert = new RepeatedStatement(db, "INSERT OR REPLACE INTO parents VALUES ($kind, $parents)");
                    foreach (var kind in batch)
                    {
                        known[kind] = [.. ofKind[kind].Where(parent => parent.Length > 0).Distinct().Order(StringComparer.Ordinal)];
                        insert.Run(kind, string.Join(' ', known[kind]));
                    }

                    transaction.Commit();
                },
                cancel);
            level = [.. level.SelectMany(kind => known.GetValueOrDefault(kind) ?? []).Where(seen.Add)];
        }

        return (known, missing);
    }

    private async Task<int> AskAsync(
        List<string> unknown, string what, Func<IEnumerable<string>, string> question,
        Action<IReadOnlyList<string>, List<Dictionary<string, string>>> save, CancellationToken cancel)
    {
        var batches = (await AskFastAsync(unknown, what, question, save, cancel)).Chunk(WikidataClient.BatchSize).ToList();
        var failed = 0;
        var failedInARow = 0;
        for (var i = 0; i < batches.Count; i++)
        {
            if (i % ReportEvery == 0)
            {
                report($"Wikidata: {what}, {i:N0} of {batches.Count:N0} requests");
            }

            var rows = await wikidata.AskAsync(question(batches[i]), cancel);
            if (rows is null)
            {
                failed++;
                failedInARow++;
                if (failedInARow == GiveUpAfterFailuresInARow)
                {
                    return failed + (batches.Count - 1 - i);           // Wikidata is away: no use asking all the rest
                }

                continue;
            }

            failedInARow = 0;
            save(batches[i], rows);
            await wikidata.RestAsync(cancel);
        }

        return failed;
    }

    /// <summary>
    /// Asks the fast server first, when there is more to ask than one request to Wikidata holds. Returns what is still to be asked:
    /// nothing when all came in, and everything from the first request it did not answer. No rows at all for a big request counts as
    /// no answer, so a server that lost its data does not leave every item without a kind.
    /// </summary>
    private async Task<IReadOnlyList<string>> AskFastAsync(
        List<string> unknown, string what, Func<IEnumerable<string>, string> question,
        Action<IReadOnlyList<string>, List<Dictionary<string, string>>> save, CancellationToken cancel)
    {
        if (unknown.Count <= WikidataClient.BatchSize)
        {
            return unknown;
        }

        var done = 0;
        foreach (var batch in unknown.Chunk(WikidataClient.FastBatchSize))
        {
            report($"Wikidata: {what}, {done:N0} of {unknown.Count:N0} from the fast server");
            var rows = await wikidata.AskFastAsync(question(batch), cancel);
            if (rows is null || rows.Count == 0)
            {
                report($"the fast server did not answer: asking Wikidata itself for the other {unknown.Count - done:N0} (slow)");
                break;
            }

            save(batch, rows);
            done += batch.Length;
            await wikidata.RestAsync(cancel);
        }

        return unknown[done..];
    }

    /// <summary>Of several populations (censuses, or with and without suburbs) the highest.</summary>
    private WikidataItem ItemOf(IEnumerable<Dictionary<string, string>> rows)
    {
        var kinds = new SortedSet<string>(StringComparer.Ordinal);
        var population = 0L;
        var heritage = false;
        foreach (var row in rows)
        {
            var value = row.GetValueOrDefault("value");
            switch (row.GetValueOrDefault("p")?.Split('/')[^1])
            {
                case "P31" when WikidataClient.NumberOf(value) is { Length: > 0 } kind:
                    kinds.Add(kind);
                    break;
                case "P1082" when double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var people):
                    population = Math.Max(population, (long)people);
                    break;
                case "P1435":
                    heritage |= WikidataClient.NumberOf(value) == worldHeritage;
                    break;
            }
        }

        return new WikidataItem([.. kinds], population, heritage);
    }

    private static string[] Split(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var db = Database.OpenOrCreate(path);
        db.Run("CREATE TABLE IF NOT EXISTS items (wikidata TEXT PRIMARY KEY, kinds TEXT NOT NULL, population INTEGER NOT NULL, heritage INTEGER NOT NULL) WITHOUT ROWID");
        db.Run("CREATE TABLE IF NOT EXISTS parents (kind TEXT PRIMARY KEY, parents TEXT NOT NULL) WITHOUT ROWID");
        return db;
    }
}
