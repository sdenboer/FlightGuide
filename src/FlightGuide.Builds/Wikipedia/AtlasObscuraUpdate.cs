namespace FlightGuide.Builds.Wikipedia;

/// <summary>
/// "atlas": asks Wikidata which places are on Atlas Obscura and puts them in wiki.sqlite, without
/// building the whole file again. When Wikidata does not give the whole list, the places stored before are kept.
/// </summary>
internal sealed class AtlasObscuraUpdate(AtlasObscuraQuery query, string wikiPath, Action<string> report)
{
    public async Task RunAsync(CancellationToken cancel)
    {
        if (!File.Exists(wikiPath))
        {
            throw new FileNotFoundException("There is no Wikipedia data yet: build it first (wiki).", wikiPath);
        }

        var started = DateTime.UtcNow;
        var found = await query.PlacesAsync(cancel);
        if (!found.Complete)
        {
            report($"warning: Wikidata did not give the whole Atlas Obscura list ({found.Places.Count:N0} places came in). Nothing was changed; run atlas again later.");
            return;
        }

        using (var db = Database.OpenToChange(wikiPath))
        {
            using var transaction = db.BeginTransaction();
            AtlasObscuraTable.Replace(db, found, report);
            db.SaveInfo("atlas_obscura", Database.NowText());
            db.SaveInfo("built", Database.NowText());                // so FlightGuide offers it as an update
            transaction.Commit();
        }

        report($"done in {(DateTime.UtcNow - started).TotalMinutes:N1} min");
    }
}
