using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Settings;

/// <summary>
/// One of your settings files: which settings it has, in groups. A setting is found by its name, inside its group or outside any group.
/// </summary>
internal sealed class SettingsFile(string name, IReadOnlyDictionary<string, string[]> groups)
{
    /// <summary>What you set on the page.</summary>
    public static SettingsFile Page { get; } = new("settings.json", new Dictionary<string, string[]>
    {
        ["guide"] =
        [
            nameof(GuideSettings.UseAi), nameof(GuideSettings.GuideMode), nameof(GuideSettings.PilotName),
            nameof(GuideSettings.ClaudeModel),
            nameof(GuideSettings.OpenAiModel), nameof(GuideSettings.GeminiModel), nameof(GuideSettings.MaxModelPrice),
            nameof(GuideSettings.SpeaksUp), nameof(GuideSettings.SpeaksUpSeconds), nameof(GuideSettings.StoryDistance),
            nameof(GuideSettings.Stories), nameof(GuideSettings.StoryAfterSeconds), nameof(GuideSettings.FollowUpPhrases),
        ],
        ["voice"] = [nameof(GuideSettings.Voice), nameof(GuideSettings.VoiceSpeed), nameof(GuideSettings.HeadsetSound)],
        ["microphone"] =
        [
            nameof(GuideSettings.MicName), nameof(GuideSettings.PttKey), nameof(GuideSettings.PttBeeps), nameof(GuideSettings.QuietKey),
            nameof(GuideSettings.CommentaryKeys),
            nameof(GuideSettings.WhisperModel), nameof(GuideSettings.WhisperDevice),
        ],
        ["ranges"] =
        [
            nameof(GuideSettings.RangeMode), nameof(GuideSettings.LookupAheadNm), nameof(GuideSettings.AroundNm),
            nameof(GuideSettings.CourseAheadNm), nameof(GuideSettings.CourseWindowSeconds), nameof(GuideSettings.NearbyTownsNm),
        ],
        ["recommendations"] = [nameof(GuideSettings.RecommendationsNm), nameof(GuideSettings.RecommendationsCount)],
        ["alongRoute"] =
        [
            nameof(GuideSettings.RouteCorridorNm), nameof(GuideSettings.RouteSections), nameof(GuideSettings.RoutePlacesPerSection),
        ],
        ["app"] =
        [
            nameof(GuideSettings.TileUrl), nameof(GuideSettings.DebugMode), nameof(GuideSettings.DebugConversation),
        ],
    });

    /// <summary>The places you hid or picked on the page.</summary>
    public static SettingsFile MyPlaces { get; } = new("my-places.json", new Dictionary<string, string[]>
    {
        [NoGroup] = [nameof(GuideSettings.HiddenPlaces), nameof(GuideSettings.PickedPlaces)],
    });

    /// <summary>What only you change, in an editor.</summary>
    public static SettingsFile Tuning { get; } = new("tuning.json", new Dictionary<string, string[]>
    {
        ["flight"] =
        [
            nameof(GuideSettings.MinSpeedKnots), nameof(GuideSettings.HistoryStepSeconds), nameof(GuideSettings.GroundAroundNm),
            nameof(GuideSettings.AheadMinNm), nameof(GuideSettings.PassedWindowSeconds), nameof(GuideSettings.CrossedShowSeconds),
        ],
        ["lookups"] = [nameof(GuideSettings.LookupEverySeconds)],
        ["lists"] = [nameof(GuideSettings.PlacesPerSource), nameof(GuideSettings.ListSizes), nameof(GuideSettings.NotableFirst)],
        ["townsAndAirports"] =
        [
            nameof(GuideSettings.BigCitiesNm), nameof(GuideSettings.TownTypes), nameof(GuideSettings.AirportNm), nameof(GuideSettings.AirportTypes),
        ],
        ["skyline"] =
        [
            nameof(GuideSettings.SkylineNm), nameof(GuideSettings.SkylineHalfAngleDegrees), nameof(GuideSettings.SkylineMinRiseMetres),
            nameof(GuideSettings.SkylineShow),
        ],
        ["below"] = [nameof(GuideSettings.BelowNm), nameof(GuideSettings.BelowAreaNm), nameof(GuideSettings.BelowKinds)],
        ["lookAndFind"] =
        [
            nameof(GuideSettings.LookNm), nameof(GuideSettings.LookShareOfDistance), nameof(GuideSettings.LookResults),
            nameof(GuideSettings.FindNm), nameof(GuideSettings.FindResults),
        ],
        ["conversation"] =
        [
            nameof(GuideSettings.LesserKnownAfterSeconds), nameof(GuideSettings.RememberedExchanges), nameof(GuideSettings.LongestAnswerTokens),
        ],
        ["speechRecognition"] = [nameof(GuideSettings.ShortestSpeechSeconds), nameof(GuideSettings.NoSpeechThreshold)],
    });

    private const string NoGroup = "";

    /// <summary>What is private, can have a key in it or is long: the log only says that it changed.</summary>
    private static readonly HashSet<string> NotInTheLog =
    [
        .. new[]
        {
            nameof(GuideSettings.PilotName), nameof(GuideSettings.TileUrl), nameof(GuideSettings.FollowUpPhrases),
            nameof(GuideSettings.HiddenPlaces), nameof(GuideSettings.PickedPlaces),
        }.Select(JsonName),
    ];

    private static readonly JsonNodeOptions AnyCase = new() { PropertyNameCaseInsensitive = true };

    private static readonly JsonDocumentOptions EditedByHand = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        AllowDuplicateProperties = false,
    };

    private static readonly JsonSerializerOptions SettingOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,                // "Zürich" stays readable
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public string Name => name;

    public IEnumerable<string> SettingNames => groups.Values.SelectMany(names => names);

    /// <summary>The settings in this text that belong in this file, without their groups. Throws a JsonException when there is a mistake in it.</summary>
    public JsonObject Read(string text)
    {
        var found = ReadAnySetting(text);
        var mine = new JsonObject(AnyCase);
        foreach (var setting in SettingNames.Select(JsonName).Where(found.ContainsKey))
        {
            mine[setting] = found[setting]?.DeepClone();
        }

        ReadHiddenNamesAsPlaces(mine);
        ToSettings(mine);                                                     // a value of the wrong kind is a mistake in this file
        return mine;
    }

    /// <summary>Until version 1.0 a hidden place was only a name.</summary>
    private static void ReadHiddenNamesAsPlaces(JsonObject settings)
    {
        if (settings[JsonName(nameof(GuideSettings.HiddenPlaces))] is not JsonArray hidden)
        {
            return;
        }

        for (var i = 0; i < hidden.Count; i++)
        {
            if (hidden[i]?.GetValueKind() == JsonValueKind.String)
            {
                hidden[i] = new JsonObject { [JsonName(nameof(HiddenPlace.Name))] = hidden[i]!.GetValue<string>() };
            }
        }
    }

    /// <summary>Every setting in the text, whichever file it belongs in.</summary>
    private JsonObject ReadAnySetting(string text)
    {
        var settings = new JsonObject(AnyCase);
        foreach (var (key, value) in Parse(text))
        {
            if (IsGroup(key, value))
            {
                foreach (var (setting, inGroup) in value!.AsObject())
                {
                    settings[setting] = inGroup?.DeepClone();
                }
            }
            else
            {
                settings[key] = value?.DeepClone();
            }
        }

        return settings;
    }

    public string Write(GuideSettings settings)
    {
        var all = ToJson(settings);
        var file = new JsonObject();
        foreach (var (group, names) in groups)
        {
            var target = group == NoGroup ? file : new JsonObject();
            foreach (var setting in names.Select(JsonName))
            {
                target[setting] = all[setting]?.DeepClone();
            }

            if (group != NoGroup)
            {
                file[group] = target;
            }
        }

        return file.ToJsonString(SettingOptions);
    }

    /// <summary>What is different, for the log: "voiceSpeed: 1 -> 1.2".</summary>
    public static IReadOnlyList<string> Changes(GuideSettings before, GuideSettings after)
    {
        var old = ToJson(before);
        var changes = new List<string>();
        foreach (var (setting, value) in ToJson(after))
        {
            if (!JsonNode.DeepEquals(old[setting], value))
            {
                changes.Add(NotInTheLog.Contains(setting) ? $"{setting} changed" : $"{setting}: {old[setting]?.ToJsonString()} -> {value?.ToJsonString()}");
            }
        }

        return changes;
    }

    private static JsonObject ToJson(GuideSettings settings) => JsonSerializer.SerializeToNode(settings, SettingOptions)!.AsObject();

    /// <summary>What is not there gets its default.</summary>
    public static GuideSettings ToSettings(JsonObject values) => values.Deserialize<GuideSettings>(SettingOptions)!;

    private static JsonObject Parse(string text) =>
        JsonNode.Parse(text, AnyCase, EditedByHand) as JsonObject ?? throw new JsonException("The file does not start with { and end with }.");

    /// <summary>"voice" is a group, and also the name of a setting in it.</summary>
    private bool IsGroup(string key, JsonNode? value) => value is JsonObject && groups.Keys.Contains(key, StringComparer.OrdinalIgnoreCase);

    private static string JsonName(string setting) => JsonNamingPolicy.CamelCase.ConvertName(setting);
}
