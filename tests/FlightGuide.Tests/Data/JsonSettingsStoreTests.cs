using System.Text.Json;
using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Settings;

namespace FlightGuide.Tests.Data;

/// <summary>settings.json, my-places.json and tuning.json: what is where, the conversion from the one long file, and files with a mistake in them.</summary>
public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("flightguide-settings-").FullName;
    private readonly List<string> log = [];

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private JsonSettingsStore Store() => new(folder, log.Add);

    private string PathOf(string file) => Path.Combine(folder, file);

    private string Text(string file) => File.ReadAllText(PathOf(file));

    private string[] Copies(string pattern) => Directory.GetFiles(folder, pattern);

    /// <summary>As an editor saves it. The time is moved on, because two writes can fall in the same tick of the clock.</summary>
    private void Edit(string file, string text)
    {
        var changed = File.Exists(PathOf(file)) ? File.GetLastWriteTimeUtc(PathOf(file)) : DateTime.UtcNow;
        File.WriteAllText(PathOf(file), text);
        File.SetLastWriteTimeUtc(PathOf(file), changed.AddSeconds(1));
    }

    private static string AsText(GuideSettings settings) => JsonSerializer.Serialize(settings);

    // ----- the hotkeys
    [Fact]
    public void The_keys_from_before_the_new_names_still_work_and_the_commentary_keys_are_kept()
    {
        Edit("settings.json", """{ "microphone": { "pttKey": "F9", "quietKey": "F10" } }""");
        var store = Store();
        store.Save(store.Current.WithKeyOf(CommentaryType.All[0], "F11"));

        var read = Store().Current;

        Assert.Equal(["F9", "F10", "F11", "", ""], Hotkey.All.Select(hotkey => hotkey.KeyIn(read)));
    }

    // ----- a file that is in use
    [Fact]
    public void While_an_editor_has_a_file_locked_the_settings_stay_and_the_change_is_read_afterwards()
    {
        Edit("settings.json", """{ "pttKey": "F9" }""");
        var store = Store();
        Assert.Equal("F9", store.Current.PttKey);
        Edit("settings.json", """{ "pttKey": "F10" }""");

        using (new FileStream(PathOf("settings.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal("F9", store.Current.PttKey);
        }

        Assert.Equal("F10", store.Current.PttKey);
    }

    // ----- what is where
    [Fact]
    public void Every_setting_is_in_one_file_except_the_recalculated_ranges_and_the_sassy_guide()
    {
        string[] recalculated =
        [
            nameof(GuideSettings.TrackAheadNm), nameof(GuideSettings.TrackWidthNm), nameof(GuideSettings.CourseWidthNm),
            nameof(GuideSettings.PassedWidthNm), nameof(GuideSettings.ForgetNm), nameof(GuideSettings.CustomRanges),
        ];
        string[] untilTheAppStops = [nameof(GuideSettings.Sassy)];
        var inTheFiles = new[] { SettingsFile.Page, SettingsFile.MyPlaces, SettingsFile.Tuning }.SelectMany(file => file.SettingNames);

        var all = typeof(GuideSettings).GetProperties().Select(property => property.Name);

        Assert.Equal(all.Order(), inTheFiles.Concat(recalculated).Concat(untilTheAppStops).Order());
    }

    [Fact]
    public void Someone_new_flies_with_dynamic_ranges_without_ai_and_with_the_defaults()
    {
        Assert.Equal(AsText(new GuideSettings { RangeMode = RangeMode.Dynamic, UseAi = false }), AsText(Store().Current));
        Assert.Empty(Directory.GetFiles(folder));
    }

    [Fact]
    public void A_settings_file_from_before_the_switch_keeps_the_ai_on()
    {
        Edit("settings.json", """{ "guide": { "guideMode": "gemini" } }""");

        Assert.True(Store().Current.UseAi);
        Assert.Equal(GuideAi.Gemini, Store().Current.Ai());
    }

    [Fact]
    public void With_a_mistake_in_the_file_and_nothing_to_go_back_to_the_defaults_are_those_of_someone_new()
    {
        Edit("settings.json", "{");

        var settings = Store().Current;

        Assert.False(settings.UseAi);
        Assert.Equal(RangeMode.Dynamic, settings.RangeMode);
    }

    [Fact]
    public void A_hidden_place_from_before_it_had_a_spot_is_still_hidden()
    {
        Edit("my-places.json", """{ "hiddenPlaces": ["Vecht", { "name": "Utrecht", "lat": 52.09, "lon": 5.12 }] }""");

        Assert.Equal([new HiddenPlace("Vecht"), new HiddenPlace("Utrecht", 52.09, 5.12)], Store().Current.HiddenPlaces);
    }

    [Fact]
    public void The_chosen_ai_is_remembered_while_ai_is_off()
    {
        var store = Store();
        store.Save(new GuideSettings { GuideMode = "gemini", GeminiModel = "some-model" });

        store.Save(store.Current with { UseAi = false });
        Assert.Null(Store().Current.Ai());

        store.Save(store.Current with { UseAi = true });
        Assert.Equal((GuideAi.Gemini, "some-model"), (Store().Current.Ai(), Store().Current.GeminiModel));
    }

    [Fact]
    public void What_is_saved_is_read_again_in_groups()
    {
        var saved = new GuideSettings { SpeaksUpSeconds = 90, StoryDistance = StoryDistance.Far, VoiceSpeed = 1.2, HeadsetSound = HeadsetSound.Medium, HiddenPlaces = [new HiddenPlace("Vecht", 52.1, 5.1)] };

        Store().Save(saved);

        Assert.Equal(AsText(saved), AsText(Store().Current));
        var file = JsonNode.Parse(Text("settings.json"))!;
        Assert.Equal(["guide", "voice", "microphone", "ranges", "recommendations", "alongRoute", "app"], file.AsObject().Select(group => group.Key));
        Assert.Equal(1.2, (double)file["voice"]!["voiceSpeed"]!);
        Assert.Equal("Medium", (string)file["voice"]!["headsetSound"]!);
        Assert.Contains("Vecht", Text("my-places.json"));
        Assert.False(File.Exists(PathOf("tuning.json")));
    }

    [Fact]
    public void Tuning_may_have_comments_and_leave_things_out_and_saving_never_touches_it()
    {
        const string Tuning = """
            {
              // shorter memory
              "conversation": { "rememberedExchanges": 4, },
              "lookups": { "lookupEverySeconds": { "wikipedia": 5 } },
            }
            """;
        Edit("tuning.json", Tuning);
        var store = Store();

        Assert.Equal(4, store.Current.RememberedExchanges);
        Assert.Equal(new LookupSeconds(1, 5, 1), store.Current.LookupEverySeconds);
        Assert.Equal(new GuideSettings().LongestAnswerTokens, store.Current.LongestAnswerTokens);
        Assert.Empty(store.Problems);

        store.Save(store.Current with { Voice = "bf_emma" });
        Assert.Equal(Tuning, Text("tuning.json"));
    }

    [Fact]
    public void A_change_in_an_editor_works_straight_away()
    {
        var store = Store();
        Assert.Equal(30, store.Current.MinSpeedKnots);

        Edit("tuning.json", """{ "flight": { "minSpeedKnots": 45 } }""");

        Assert.Equal(45, store.Current.MinSpeedKnots);
    }

    [Fact]
    public void The_sassy_guide_stays_on_only_until_the_app_stops()
    {
        Edit("settings.json", """{ "guide": { "sassy": true } }""");
        var store = Store();
        Assert.False(store.Current.Sassy);

        store.Save(store.Current with { Sassy = true });
        Assert.True(store.Current.Sassy);

        store.Save(store.Current with { VoiceSpeed = 1.2 });
        Assert.True(store.Current.Sassy);
        Assert.False(Store().Current.Sassy);
    }

    [Fact]
    public void The_detail_log_tells_what_changed_but_not_what_is_private()
    {
        var details = new List<string>();
        var store = new JsonSettingsStore(folder, log.Add, details.Add);
        store.Save(store.Current with { VoiceSpeed = 1.2, PilotName = "Amelia", TileUrl = "https://tiles.example/?key=secret" });

        Assert.Equal("Settings changed: pilotName changed; voiceSpeed: 1 -> 1.2; tileUrl changed", details[^1]);
    }

    // ----- a mistake in a file
    [Theory]
    [InlineData("{ \"guide\": { \"pilotName\": \"Amelia\" ")]
    [InlineData("{ \"recommendations\": { \"recommendationsNm\": \"far\" } }")]
    [InlineData("")]
    public void A_broken_settings_file_is_reported_and_kept_when_the_page_saves(string broken)
    {
        Edit("settings.json", broken);
        var store = Store();

        store.Save(store.Current with { PilotName = "Bessie" });

        Assert.Equal(broken, File.ReadAllText(Assert.Single(Copies("settings.json.broken-*"))));
        Assert.Contains("settings.json has a mistake", Assert.Single(store.Problems));
        Assert.Equal(store.Problems, log);
        Assert.Equal("Bessie", Store().Current.PilotName);
    }

    [Fact]
    public void A_mistake_while_the_app_runs_keeps_the_last_saved_values_until_it_is_repaired()
    {
        var store = Store();
        store.Save(store.Current with { PilotName = "Amelia", HiddenPlaces = [new HiddenPlace("Vecht", 52.1, 5.1)] });
        Edit("settings.json", "{");
        Edit("my-places.json", "[]");

        Assert.Equal(("Amelia", "Vecht"), (store.Current.PilotName, store.Current.HiddenPlaces.Single().Name));
        Assert.Equal(2, store.Problems.Count);
        Assert.Single(Copies("my-places.json.broken-*"));

        Edit("settings.json", """{ "guide": { "pilotName": "Bessie" } }""");
        Edit("my-places.json", "{}");
        Assert.Equal("Bessie", store.Current.PilotName);
        Assert.Empty(store.Problems);
    }

    [Fact]
    public void A_mistake_in_tuning_gives_the_defaults_and_leaves_the_file_alone()
    {
        Edit("tuning.json", """{ "flight": { "minSpeedKnots": "fast" } }""");
        var store = Store();

        Assert.Equal(30, store.Current.MinSpeedKnots);
        Assert.Contains("tuning.json has a mistake", Assert.Single(store.Problems));
        Assert.Equal([PathOf("tuning.json")], Directory.GetFiles(folder));
    }
}
