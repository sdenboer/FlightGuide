using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Guide;

namespace FlightGuide.Core.Services.Settings;

/// <summary>Your settings on the page.</summary>
public sealed class SettingsEditor(ISettingsStore store, ISecretStore secrets, ModelChoices models)
{
    public const string SerperKeyName = "SERPER_API_KEY";

    /// <summary>What the page sends back for a key it was not allowed to see.</summary>
    public const string HiddenKeyMark = "••••";

    /// <summary>The default models cost no more than this, so there is always one to choose.</summary>
    public const double LeastMaxModelPrice = 2.5;

    private const int KeyCharactersShown = 4;
    public const double LeastAroundNm = 1;
    public const double LeastCourseAheadNm = 3;
    public const double MostCourseAheadNm = 60;
    public const int LeastCourseWindowSeconds = 60;
    public const int MostCourseWindowSeconds = 20 * 60;
    public const double LeastNearbyTownsNm = 1;
    public const double MostNearbyTownsNm = 50;
    private const int LeastSpeaksUpSeconds = 10;
    private const int MostSpeaksUpSeconds = 60 * 60;
    private const int LeastStoryAfterSeconds = 60;
    private const int MostStoryAfterSeconds = 60 * 60;
    public const double LeastRecommendationsNm = Recommendations.LeastRadiusNm;
    public const double MostRecommendationsNm = Recommendations.MostRadiusNm;
    public const int LeastRecommendations = Recommendations.LeastOnPage;
    public const int MostRecommendations = Recommendations.HighestMostOnPage;
    public const double LeastRouteCorridorNm = RoutePlaces.LeastCorridorNm;
    public const double MostRouteCorridorNm = RoutePlaces.MostCorridorNm;
    public const int LeastRouteSections = RoutePlaces.LeastSections;
    public const int MostRouteSections = RoutePlaces.MostSections;
    public const int LeastRoutePlacesPerSection = RoutePlaces.LeastPerSection;
    public const int MostRoutePlacesPerSection = RoutePlaces.MostPerSection;
    public const double LeastVoiceSpeed = 0.5;
    public const double MostVoiceSpeed = 2;

    /// <summary>What is wrong with your settings files, in words.</summary>
    public IReadOnlyList<string> Problems => store.Problems;

    public GuideSettings Current => store.Current;

    /// <summary>The settings as the page shows them; the API keys only by their last 4 characters.</summary>
    public PageSettings Read() => new(
        store.Current,
        KeyEnd(GuideAi.Claude.KeyName),
        KeyEnd(GuideAi.OpenAi.KeyName),
        KeyEnd(GuideAi.Gemini.KeyName),
        KeyEnd(SerperKeyName),
        GuideAi.All.ToDictionary(ai => ai, ai => models.For(ai, store.Current)));

    /// <summary>Saves a change of the settings. All of it works straight away. Returns what else was changed because of it, in words.</summary>
    public IReadOnlyList<string> Save(Func<GuideSettings, GuideSettings> change)
    {
        var now = store.Current;
        var changed = WithinLimits(change(now), now);
        var notes = new List<string>();
        store.Save(changed.MaxModelPrice < now.MaxModelPrice ? models.WithinMaxPrice(changed, notes) : changed);
        return notes;
    }

    /// <summary>Saves an API key; an empty one removes it. One that starts with the dots is the hidden old key sent back.</summary>
    public void SaveKey(string name, string sent)
    {
        var key = sent.Trim();
        if (!key.StartsWith(HiddenKeyMark, StringComparison.Ordinal) && key != secrets.Load(name))
        {
            secrets.Save(name, key);
        }
    }

    /// <summary>
    /// Adds a place to your picks, or takes it off again (by its id). Taking it off is not hiding it: the place goes back to
    /// wherever the guide book would have it anyway. Returns your picks.
    /// </summary>
    public IReadOnlyList<PickedPlace> SetPicked(PickedPlace place, bool pick)
    {
        var picked = store.Current.PickedPlaces.Where(other => other.Id != place.Id).ToList();
        if (pick)
        {
            picked.Add(place);
        }

        store.Save(store.Current with { PickedPlaces = picked });
        return picked;
    }

    /// <summary>Hides a place from the guide book.</summary>
    public void Hide(HiddenPlace place)
    {
        var hidden = store.Current.HiddenPlaces.Append(place).Distinct().OrderBy(other => other.Name, StringComparer.CurrentCultureIgnoreCase);
        store.Save(store.Current with { HiddenPlaces = [.. hidden] });
    }

    private string KeyEnd(string name)
    {
        var key = secrets.Load(name);
        return key.Length == 0 ? "" : HiddenKeyMark + key[^Math.Min(KeyCharactersShown, key.Length)..];
    }

    private static GuideSettings WithinLimits(GuideSettings changed, GuideSettings now) => changed with
    {
        LookupAheadNm = Within(changed.LookupAheadNm, now.LookupAheadNm, FlightRanges.LeastLookAheadNm, FlightRanges.MostLookAheadNm),
        AroundNm = Within(changed.AroundNm, now.AroundNm, LeastAroundNm, FlightRanges.MostAroundNm),
        CourseAheadNm = Within(changed.CourseAheadNm, now.CourseAheadNm, LeastCourseAheadNm, MostCourseAheadNm),
        CourseWindowSeconds = Within(changed.CourseWindowSeconds, now.CourseWindowSeconds, LeastCourseWindowSeconds, MostCourseWindowSeconds),
        RecommendationsNm = Within(changed.RecommendationsNm, now.RecommendationsNm, LeastRecommendationsNm, MostRecommendationsNm),
        RecommendationsCount = Within(changed.RecommendationsCount, now.RecommendationsCount, LeastRecommendations, MostRecommendations),
        RouteCorridorNm = Within(changed.RouteCorridorNm, now.RouteCorridorNm, LeastRouteCorridorNm, MostRouteCorridorNm),
        RouteSections = Within(changed.RouteSections, now.RouteSections, LeastRouteSections, MostRouteSections),
        RoutePlacesPerSection = Within(changed.RoutePlacesPerSection, now.RoutePlacesPerSection, LeastRoutePlacesPerSection, MostRoutePlacesPerSection),
        NearbyTownsNm = Within(changed.NearbyTownsNm, now.NearbyTownsNm, LeastNearbyTownsNm, MostNearbyTownsNm),
        FollowUpPhrases = changed.FollowUpPhrases == now.FollowUpPhrases ? now.FollowUpPhrases : MoreRequest.Usable(changed.FollowUpPhrases),
        MaxModelPrice = Math.Max(changed.MaxModelPrice, LeastMaxModelPrice),
        SpeaksUpSeconds = Within(changed.SpeaksUpSeconds, now.SpeaksUpSeconds, LeastSpeaksUpSeconds, MostSpeaksUpSeconds),
        StoryAfterSeconds = Within(changed.StoryAfterSeconds, now.StoryAfterSeconds, LeastStoryAfterSeconds, MostStoryAfterSeconds),
        PilotName = changed.PilotName.Trim(),
        VoiceSpeed = Within(changed.VoiceSpeed, now.VoiceSpeed, LeastVoiceSpeed, MostVoiceSpeed),
        TileUrl = changed.TileUrl.Trim(),
    };

    /// <summary>A number outside the limits is moved to the nearest one. One that did not change stays as it is, also when you set it outside them in a file.</summary>
    private static double Within(double changed, double now, double least, double most) => changed.Equals(now) ? now : Math.Clamp(changed, least, most);

    private static int Within(int changed, int now, int least, int most) => changed == now ? now : Math.Clamp(changed, least, most);
}
