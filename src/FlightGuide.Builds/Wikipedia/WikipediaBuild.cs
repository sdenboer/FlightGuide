using System.Globalization;
using System.Text.Json;

namespace FlightGuide.Builds.Wikipedia;

/// <summary>
/// Builds wiki.sqlite: every geotagged Wikipedia article with its position, Wikipedia's own type label, its length, in how many
/// Wikipedias it exists (how well known it is) and, for events and well-known places, every type Wikidata gives them (in a table of
/// their own). It also stores which places are on Atlas Obscura (from Wikidata, see <see cref="AtlasObscuraQuery"/>). Per language
/// it reads four of Wikipedia's database dumps. The same place in several languages has the same Wikidata number, so it becomes one
/// entry, with its title in the first language of the list when it has an article there, also when that article has no position of
/// its own.
/// </summary>
/// <param name="addFame">Adds how famous each place is to the finished file, before it takes the place of the old one.</param>
internal sealed class WikipediaBuild(
    DumpDownloads downloads, EventFacts eventFacts, AtlasObscuraQuery atlasObscura, string outputPath, IReadOnlyList<string> languages, Action<string> report,
    Func<string, CancellationToken, Task>? addFame = null)
{
    private readonly WikipediaReader reader = new(report);

    public async Task RunAsync(CancellationToken cancel)
    {
        var started = DateTime.UtcNow;
        var places = await ReadPlacesAsync(cancel);
        var typesState = await AddTypesAsync(places, cancel);
        var curious = await atlasObscura.PlacesAsync(cancel);
        if (!curious.Complete)
        {
            report($"warning: Wikidata did not give the whole Atlas Obscura list ({curious.Places.Count:N0} places came in). Run atlas later to complete it.");
        }

        report($"saving {places.Count:N0} places");
        var newFile = outputPath + ".new";
        Save(newFile, places, typesState, curious);
        if (addFame is not null)
        {
            await addFame(newFile, cancel);
        }

        CheckedReplacement.Replace(newFile, outputPath, DataCounts.OfWikipedia, report);
        report($"done: {places.Count:N0} places from {string.Join(", ", languages)} in {(DateTime.UtcNow - started).TotalMinutes:N0} min");
    }

    /// <summary>The articles of all languages, with one entry for each place.</summary>
    private async Task<IReadOnlyCollection<WikipediaArticle>> ReadPlacesAsync(CancellationToken cancel)
    {
        var places = new Dictionary<string, WikipediaArticle>();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        try
        {
            var files = StartDownloads(stop.Token);
            foreach (var language in languages)
            {
                var paths = new Dictionary<string, string>();
                foreach (var dump in WikipediaReader.DumpNames)
                {
                    paths[dump] = await files[(language, dump)];
                }

                var articles = await Task.Run(() => reader.Read(language, titleLanguage: languages[0], paths), cancel);
                foreach (var (key, article) in articles)
                {
                    if (!places.TryAdd(key, article))
                    {
                        places[key].Add(article);
                    }
                }

                report($"{language}: {articles.Count:N0} articles, {places.Count:N0} places so far");
            }
        }
        finally
        {
            await stop.CancelAsync();                    // after a failure: no more downloads
        }

        return places.Values;
    }

    /// <summary>All the downloads, one at a time, starting now: the next dumps come in while the reading of the ones before them goes on.</summary>
    private Dictionary<(string Language, string Dump), Task<string>> StartDownloads(CancellationToken cancel)
    {
        var files = new Dictionary<(string Language, string Dump), Task<string>>();
        var previous = Task.CompletedTask;
        foreach (var language in languages)
        {
            foreach (var dump in WikipediaReader.DumpNames)
            {
                var before = previous;
                var next = Task.Run(
                    async () =>
                    {
                        await before;
                        return await downloads.EnsureAsync(language, dump, cancel);
                    },
                    cancel);
                files[(language, dump)] = next;
                previous = next;
            }
        }

        return files;
    }

    /// <summary>
    /// Asks Wikidata for the types and year of each event, and for the types of the well-known places that Wikipedia's own label says
    /// too little about. Returns "wikidata", "partial" (some requests failed), or "none".
    /// </summary>
    private async Task<string> AddTypesAsync(IReadOnlyCollection<WikipediaArticle> places, CancellationToken cancel)
    {
        var events = places.Where(article => article.Type == "event" && article.Wikidata is not null).ToList();
        var wellKnown = places.Where(article => article.IsWellKnownWithBroadType && article.Wikidata is not null).ToList();
        if (events.Count + wellKnown.Count == 0)
        {
            return "none";
        }

        report($"asking Wikidata about {events.Count:N0} events and {wellKnown.Count:N0} well-known places");
        var found = await eventFacts.OfAsync(events.Concat(wellKnown).Select(article => article.Wikidata!), cancel);
        foreach (var article in events)
        {
            article.Types = found.Types.GetValueOrDefault(article.Wikidata!);
            article.Year = found.Years.TryGetValue(article.Wikidata!, out var year) ? year : null;
        }

        foreach (var article in wellKnown)
        {
            article.Types = found.Types.GetValueOrDefault(article.Wikidata!);
        }

        report($"event types: {events.Count(article => article.Types is not null):N0} of {events.Count:N0} events have one");
        report($"types of well-known places: {wellKnown.Count(article => article.Types is not null):N0} of {wellKnown.Count:N0}");
        report($"event years: {events.Count(article => article.Year is not null):N0} of {events.Count:N0}");
        if (found.FailedRequests > 0)
        {
            report($"warning: {found.FailedRequests} Wikidata requests failed, so some events and well-known places have no types. Run the build again later to fill them in.");
        }

        return found.FailedRequests == 0 ? "wikidata" : found.Types.Count == 0 ? "none" : "partial";
    }

    private void Save(string path, IReadOnlyCollection<WikipediaArticle> places, string typesState, AtlasObscuraList curious)
    {
        using var db = Database.CreateNew(path);
        WikipediaFile.CreateTables(db);
        using (var transaction = db.BeginTransaction())
        {
            WikipediaFile.AddArticles(db, places);
            WikipediaFile.AddTypes(db, places);
            AtlasObscuraTable.Replace(db, curious, report);
            transaction.Commit();
        }

        WikipediaFile.AddLocationIndex(db);
        db.SaveInfo("built", Database.NowText());
        db.SaveInfo("languages", JsonSerializer.Serialize(languages));
        db.SaveInfo("articles", places.Count.ToString(CultureInfo.InvariantCulture));
        db.SaveInfo("types", typesState);
        db.SaveInfo("atlas_obscura", curious.Complete ? "complete" : "partial");
    }
}
