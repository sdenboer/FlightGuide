using System.Text.Json.Serialization;
using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Domain.Settings;

/// <summary>
/// Every setting of the tour guide, with its default. Distances are nautical miles. The app reads your files over these defaults.
/// This part is what the page changes; what only tuning.json changes is in GuideSettings.Tuning.cs.
/// </summary>
public sealed partial record GuideSettings
{
    /// <summary>
    /// Custom: the four numbers below (look ahead, around you, course length, course window) are used, and the rest of the ranges follows
    /// from them. Dynamic: the ranges follow your speed and height instead, and those four numbers are not used.
    /// </summary>
    public RangeMode RangeMode { get; init; } = RangeMode.Custom;

    /// <summary>The map and Wikipedia lookups fetch places this far along your track and your course.</summary>
    public double LookupAheadNm { get; init; } = 20;

    /// <summary>Around you: places this close in any direction. The lookups also fetch this wide along the way.</summary>
    public double AroundNm { get; init; } = 2.7;

    /// <summary>"Recommendations": famous places this far around you, whatever your speed and height.</summary>
    public double RecommendationsNm { get; init; } = DefaultRecommendationsNm;

    /// <summary>"Recommendations": at most this many places on the page.</summary>
    public int RecommendationsCount { get; init; } = DefaultRecommendationsCount;

    /// <summary>"Along GPS route": places this far to each side of your flight plan.</summary>
    public double RouteCorridorNm { get; init; } = 5;

    /// <summary>"Along GPS route": the flight plan is cut into this many equal parts.</summary>
    public int RouteSections { get; init; } = 5;

    /// <summary>"Along GPS route": at most this many places from each part.</summary>
    public int RoutePlacesPerSection { get; init; } = 3;

    public const double DefaultRecommendationsNm = 40;

    public const int DefaultRecommendationsCount = 8;

    /// <summary>The cities and towns this far around you are in the guide book, whatever tour you fly.</summary>
    public double NearbyTownsNm { get; init; } = 15;

    /// <summary>Along your general course, about 30 km.</summary>
    public double CourseAheadNm { get; init; } = 16.0;

    /// <summary>The general course is the direction over this window. Use 3 minutes in tight canyons, 10 in open country.</summary>
    public int CourseWindowSeconds { get; init; } = 5 * 60;

    // These follow from the numbers above, see WithRanges: they are in no file.

    /// <summary>Just in front of the nose: ahead now.</summary>
    public double TrackAheadNm { get; init; } = 3.0;

    public double TrackWidthNm { get; init; } = 0.8;

    public double CourseWidthNm { get; init; } = 1.6;

    /// <summary>You passed a place when you flew within this distance of it.</summary>
    public double PassedWidthNm { get; init; } = 0.8;

    /// <summary>Places farther away than this are forgotten.</summary>
    public double ForgetNm { get; init; } = 30;

    /// <summary>Places the guide book never mentions (the look and find tools still find them).</summary>
    public IReadOnlyList<HiddenPlace> HiddenPlaces { get; init; } = [];

    /// <summary>Your picks: places you added to the guide book from the map. They stay until you take them off.</summary>
    public IReadOnlyList<PickedPlace> PickedPlaces { get; init; } = [];

    // Push-to-talk for Claude Desktop's voice mode: the mic stays muted unless you hold the key.

    /// <summary>The key or combination, such as "Shift+F12" (or the HOTAS button that spad.next turns into one). Empty: push-to-talk is off.</summary>
    public string PttKey { get; init; } = "";

    /// <summary>The key that stops the guide and keeps it from talking by itself, until you press it again. Empty: there is none.</summary>
    public string QuietKey { get; init; } = "";

    /// <summary>The keys that have the guide tell something now, by the id of the <see cref="CommentaryType"/>.</summary>
    public IReadOnlyDictionary<string, string> CommentaryKeys { get; init; } = new Dictionary<string, string>();

    public string KeyOf(CommentaryType type) => CommentaryKeys.GetValueOrDefault(type.Id) ?? "";

    public GuideSettings WithKeyOf(CommentaryType type, string key) =>
        this with { CommentaryKeys = new Dictionary<string, string>(CommentaryKeys) { [type.Id] = key } };

    /// <summary>Your microphone, or part of its name. Empty, or not connected: the Windows default one.</summary>
    public string MicName { get; init; } = "";

    /// <summary>A short beep when the mic opens and closes. Not on the page, only in the file.</summary>
    public bool PttBeeps { get; init; } = true;

    /// <summary>Off: the guide reads Wikipedia aloud, and no AI is ever asked. The choice of AI below is kept for when it is on again.</summary>
    public bool UseAi { get; init; } = true;

    // The guide through an AI's API, instead of Claude Desktop (the keys are in Windows Credential Manager).

    /// <summary>"desktop" for Claude Desktop, or the mode of a <see cref="GuideAi"/>.</summary>
    public string GuideMode { get; init; } = "desktop";

    /// <summary>The AI that answers through its API, or null: in Claude Desktop, and without generative AI.</summary>
    public GuideAi? Ai() => UseAi ? GuideAi.All.FirstOrDefault(ai => ai.Mode == GuideMode) : null;

    /// <summary>API mode: you ask FlightGuide something, and an AI's API answers.</summary>
    public bool AnswersThroughApi() => Ai() is not null;

    /// <summary>FlightGuide's own voice tells about the places, in API mode or without generative AI. Otherwise Claude Desktop does the talking.</summary>
    public bool TalksItself() => !UseAi || AnswersThroughApi();

    public string ClaudeModel { get; init; } = GuideAi.Claude.DefaultModel;

    public string OpenAiModel { get; init; } = GuideAi.OpenAi.DefaultModel;

    public string GeminiModel { get; init; } = GuideAi.Gemini.DefaultModel;

    public string ModelOf(GuideAi ai) => ai == GuideAi.Claude ? ClaudeModel : ai == GuideAi.OpenAi ? OpenAiModel : GeminiModel;

    public GuideSettings WithModel(GuideAi ai, string model) =>
        ai == GuideAi.Claude ? this with { ClaudeModel = model } : ai == GuideAi.OpenAi ? this with { OpenAiModel = model } : this with { GeminiModel = model };

    /// <summary>The page only offers models that cost at most this: dollars per million tokens of answer.</summary>
    public double MaxModelPrice { get; init; } = 10;

    /// <summary>"Sights" on the page: the guide points out the places you fly past, without a question.</summary>
    public bool SpeaksUp { get; init; } = true;

    /// <summary>After a place or an answer, the guide is quiet at least this long before it points out the next place.</summary>
    public int SpeaksUpSeconds { get; init; } = 120;

    /// <summary>How far away the places are that the guide points out.</summary>
    public StoryDistance StoryDistance { get; init; } = StoryDistance.Normal;

    /// <summary>When there is nothing to point out, the guide tells what once happened around here, or about the region you are over.</summary>
    public bool Stories { get; init; }

    /// <summary>The guide tells such a story when it has said nothing for this long.</summary>
    public int StoryAfterSeconds { get; init; } = 10 * 60;

    /// <summary>With both off, the guide only answers questions.</summary>
    public bool SpeaksWithoutAQuestion() => SpeaksUp || Stories;

    /// <summary>The guide may tell about sights: by itself, or when you press a key.</summary>
    public bool NeedsSights() => SpeaksUp || CanAskFor(type => type.Sights);

    /// <summary>The guide may tell stories: by itself, or when you press a key.</summary>
    public bool NeedsStories() => Stories || CanAskFor(type => type.Stories);

    private bool CanAskFor(Func<CommentaryType, bool> isWanted) =>
        TalksItself() && CommentaryType.All.Any(type => isWanted(type) && KeyOf(type).Length > 0);

    /// <summary>The pilot's first name, so the guide can use it. Empty: the guide does not use a name.</summary>
    public string PilotName { get; init; } = "";

    /// <summary>With Claude: a guide with a sharp tongue, who thinks a few seconds longer before answering.</summary>
    /// <remarks>Not in a file: off again after a restart.</remarks>
    public bool Sassy { get; init; }

    /// <summary>
    /// With which guide the choice for a sassy one shows and counts: only Claude. Gemini makes up facts for the sake of a remark, and
    /// OpenAI is not tried.
    /// </summary>
    public bool CanBeSassy() => Ai() == GuideAi.Claude;

    public bool IsSassy() => Sassy && CanBeSassy();

    /// <summary>When one of these is all you say, the guide goes on about what it just told. Empty: every question is a new one.</summary>
    public IReadOnlyList<string> FollowUpPhrases { get; init; } = ["tell me more"];

    public string Voice { get; init; } = "af_heart";

    /// <summary>1 is the voice's own speed, 1.2 is a fifth faster.</summary>
    public double VoiceSpeed { get; init; } = 1;

    public HeadsetSound HeadsetSound { get; init; } = HeadsetSound.Off;

    public string WhisperModel { get; init; } = "small.en";

    public const string Cpu = "cpu";

    /// <summary>What speech recognition runs on: <see cref="Cpu"/>, or the name of a graphics card.</summary>
    public string WhisperDevice { get; init; } = Cpu;

    /// <summary>Where the page's map gets its tiles, with {z}, {x} and {y} in it. Empty: OpenStreetMap's own tile server.</summary>
    public string TileUrl { get; init; } = "";

    /// <summary>Also write the log to a file, with extra detail to find problems with. What you and the guide say is not in it.</summary>
    public bool DebugMode { get; init; }

    /// <summary>In debug mode: also write what you and the guide say.</summary>
    public bool DebugConversation { get; init; }

    /// <summary>How far around you counts now: in the air, or on the ground.</summary>
    internal double AroundNowNm(FlightReading plane) => plane.IsMoving(this) ? AroundNm : GroundAroundNm;

    public PlacesLeftOut Hidden() => new(HiddenPlaces);

    /// <summary>The four numbers you chose, with the ranges that follow from them.</summary>
    [JsonIgnore]
    public FlightRanges CustomRanges => FlightRanges.Custom(LookupAheadNm, AroundNm, CourseAheadNm, CourseWindowSeconds);

    /// <summary>These settings with the ranges in use: the guide works with this, not with the numbers you typed.</summary>
    public GuideSettings WithRanges(FlightRanges ranges) => this with
    {
        LookupAheadNm = ranges.LookupAheadNm,
        AroundNm = ranges.AroundNm,
        CourseAheadNm = ranges.CourseAheadNm,
        CourseWindowSeconds = ranges.CourseWindowSeconds,
        TrackAheadNm = ranges.TrackAheadNm,
        TrackWidthNm = ranges.TrackWidthNm,
        CourseWidthNm = ranges.CourseWidthNm,
        PassedWidthNm = ranges.PassedWidthNm,
        ForgetNm = ranges.ForgetNm,
    };
}
