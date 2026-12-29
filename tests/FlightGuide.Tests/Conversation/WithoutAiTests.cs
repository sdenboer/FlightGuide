using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Conversation;

/// <summary>AI is off: the guide reads Wikipedia aloud. An AI, a web search and Whisper throw here when they are used.</summary>
public class WithoutAiTests
{
    private const string AboutTheTower = "The Tower (Dutch: Toren) is 112 metres (368 feet) high. It is old. It is made of stone. It has bells.";
    private const string OnTheTower = "The Tower is 112 metres high. It is old. It is made of stone.";

    private static readonly MapMarker Tower = new("Tower", "tower", MarkerLists.Around, null, Wikipedia: true, 52.09, 5.10);

    private readonly FakeSettings settings = new() { Current = new GuideSettings { UseAi = false, GuideMode = "gemini" } };
    private readonly FakeSecretStore secrets = new();
    private readonly FakeVoice voice = new() { IsReady = false };
    private readonly FakeTourGuide guide = new();
    private readonly FakePlaceStore places = new();
    private readonly FakeArticleTexts articles = new();
    private readonly FakeClock clock = new();
    private readonly ActivityLog log;
    private readonly PlaceFacts facts;
    private readonly VoiceChat voiceChat;

    public WithoutAiTests()
    {
        foreach (var name in GuideAi.All.Select(ai => ai.KeyName).Append(SettingsEditor.SerperKeyName))
        {
            secrets.Keys[name] = "a-key";                                    // so a key that is missing is not what keeps an AI from being asked
        }

        log = new ActivityLog(clock, new ListLogWriter());
        facts = new PlaceFacts(guide, places, articles, settings, log, clock);
        var toolbox = new ApiTools(new FakeLookAndFind(), new NoSearch(), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        var conversation = new ChatTurn(NeverAskedAi.AsChatModels(), secrets, toolbox, guide, voice, settings, new FakeInstructions(), log, clock, facts: facts);
        voiceChat = new VoiceChat(
            settings, secrets, guide, conversation, new ArticleReader(conversation, guide, voice), new NeverLoadedEars(), voice, new FakeRecorder(),
            new VoiceChatStatus(), log, clock);
    }

    private string Said => string.Join(' ', voice.Said);

    private void HasArticle(string title, string text, string language = "en")
    {
        places.Add(new Place(
            $"wiki:{title}", title, "Wikipedia tower", PlaceSource.Wikipedia, null, [new LatLon(52.09, 5.10)], HasWikipediaArticle: true, Language: language));
        articles.OnDisk[new ArticleTitle(language, title)] = new ArticleText(text, History: "Long ago.", Rest: "");
    }

    private static Story SightOf(params string[] names) => new([.. names.Select(name => new ListedPlace { Name = name, DistNm = 2 })], IsFiller: false);

    /// <summary>The background looks up the text, and then the guide speaks up.</summary>
    private void SpeakUpAbout(Story story)
    {
        guide.Stories.Enqueue(story);
        voiceChat.Step();
        facts.Step();
        clock.Advance(1);
        voiceChat.Step();
    }

    [Fact]
    public void Only_the_voice_is_loaded_and_the_guide_is_ready_without_a_key()
    {
        secrets.Keys.Clear();

        voiceChat.Step();

        Assert.True(voice.IsReady);
        Assert.Equal(GuideStatus.Ready, voiceChat.State().Status);
        Assert.Equal((true, null), (voiceChat.State().Voice.Ready, voiceChat.State().Voice.Problem));
        Assert.False(voiceChat.IsListening());
    }

    [Fact]
    public void A_sight_gets_the_opening_and_three_sentences_of_wikipedia()
    {
        HasArticle("Tower", AboutTheTower);

        SpeakUpAbout(SightOf("Tower"));

        Assert.Equal($"On your left: Tower. {OnTheTower}", Said);
        var line = Assert.Single(voiceChat.State().Conversation);
        Assert.Equal((Speaker.Guide, Said, true, true), (line.Who, line.Text, line.ByItself, line.IsFromWikipedia));
        Assert.Equal("Tower", Assert.Single(guide.Told).Places[0].Name);
        Assert.Same(guide.Told[0], Assert.Single(guide.Talked));
    }

    [Fact]
    public void Two_sights_at_once_each_get_their_text()
    {
        HasArticle("Tower", AboutTheTower);
        HasArticle("Mill", "The Mill turns.");

        SpeakUpAbout(SightOf("Tower", "Mill"));

        Assert.Equal($"On your left: Tower. {OnTheTower} The Mill turns.", Said);
    }

    [Fact]
    public void A_story_gets_its_own_opening_and_the_start_of_its_chapter_and_counts_as_heard()
    {
        var chapter = new RegionChapter(new ArticleTitle("en", "Utah"), RegionChapter.Past, "History: One. Two. Three. Four.") { Beginning = "One. Two. Three. Four." };

        SpeakUpAbout(new Story([new ListedPlace { Name = "Utah" }], IsFiller: true, chapter, "Below us: Utah."));
        voiceChat.Step();
        clock.Advance(1);
        voiceChat.Step();

        Assert.Equal("Below us: Utah. One. Two. Three.", Said);
        Assert.Equal(chapter, Assert.Single(guide.Heard));
    }

    [Fact]
    public void A_text_in_another_language_is_not_read()
    {
        HasArticle("Toren", "De toren is hoog.", language: "nl");

        SpeakUpAbout(SightOf("Toren"));

        Assert.Equal("On your left: Toren.", Said);
        Assert.False(Assert.Single(voiceChat.State().Conversation).IsFromWikipedia);
    }

    [Fact]
    public void A_story_in_another_language_is_only_the_opening()
    {
        SpeakUpAbout(new Story([new ListedPlace { Name = "Veluwe" }], IsFiller: true, new RegionChapter(new ArticleTitle("nl", "Veluwe"), RegionChapter.Past, "Een bos."), "Below us: Veluwe."));

        Assert.Equal("Below us: Veluwe.", Said);
    }

    [Fact]
    public void A_place_without_an_article_is_only_the_opening()
    {
        SpeakUpAbout(SightOf("Shed"));

        Assert.Equal("On your left: Shed.", Said);
    }

    [Fact]
    public void When_wikipedia_cannot_be_reached_the_opening_comes_after_a_short_wait()
    {
        HasArticle("Tower", AboutTheTower);
        articles.OnDisk.Clear();
        articles.Failure = new ArticlesNotAvailableException("no internet");

        SpeakUpAbout(SightOf("Tower"));
        Assert.Empty(voice.Said);

        clock.Advance(10);
        voiceChat.Step();
        Assert.Equal("On your left: Tower.", Said);
    }

    [Fact]
    public void A_place_you_have_passed_is_not_told()
    {
        HasArticle("Tower", AboutTheTower);
        guide.IsPassed = true;

        SpeakUpAbout(SightOf("Tower"));

        Assert.Empty(voice.Said);
        Assert.Empty(guide.Told);
        Assert.Empty(voiceChat.State().Conversation);
    }

    [Fact]
    public void A_place_you_click_is_read_without_an_opening()
    {
        HasArticle("Tower", AboutTheTower);
        voiceChat.Step();

        Assert.True(voiceChat.TellAbout(Tower));
        voiceChat.Step();

        Assert.Equal(OnTheTower, Said);
        Assert.True(voiceChat.State().Conversation[^1].IsFromWikipedia);
        Assert.Equal("Tower", Assert.Single(guide.Told).Places[0].Name);
    }

    [Theory]
    [InlineData("nl")]
    [InlineData(null)]
    public void A_place_you_click_without_an_english_text_gets_where_it_is(string? language)
    {
        if (language is not null)
        {
            HasArticle("Tower", "De toren is hoog.", language);
        }

        voiceChat.Step();
        voiceChat.TellAbout(Tower);
        voiceChat.Step();

        Assert.Equal("Tower is on the left, about 2 miles away. I don't have any information about it.", Said);
        Assert.False(voiceChat.State().Conversation[^1].IsFromWikipedia);
    }

    [Fact]
    public void A_section_on_the_panel_is_read_aloud()
    {
        voiceChat.Step();

        Assert.True(voiceChat.ReadAloud(new SectionBeingRead("link", "History#0"), "History", "It is old."));

        Assert.Equal("History It is old.", Said);
    }

    [Fact]
    public void The_background_collects_the_texts()
    {
        HasArticle("Tower", AboutTheTower);
        articles.OnDisk.Clear();
        guide.Current = guide.Current with { Around = [new ListedPlace { Name = "Tower", Wikipedia = true, DistNm = 1 }] };

        facts.Step();

        Assert.Equal(["en: Tower"], articles.Asked);
    }

    [Fact]
    public void A_quiet_guide_does_not_speak_up()
    {
        voiceChat.SwitchQuiet();

        SpeakUpAbout(SightOf("Shed"));

        Assert.Empty(voice.Said);
    }

    [Fact]
    public void What_you_said_just_before_switching_ai_off_goes_nowhere()
    {
        voiceChat.Press();
        voiceChat.Release();

        voiceChat.Step();
        settings.Current = settings.Current with { UseAi = true, GuideMode = "desktop" };
        voiceChat.Step();

        Assert.Empty(voiceChat.State().Conversation);
    }

    [Fact]
    public void Switching_ai_off_halfway_an_answer_stops_the_next_request()
    {
        var switchedOffHalfway = new SwitchesAiOff(settings);
        settings.Current = settings.Current with { UseAi = true };
        var toolbox = new ApiTools(new FakeLookAndFind(), new NoSearch(), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        var chatModels = new Dictionary<GuideAi, IChatModel> { [GuideAi.Gemini] = switchedOffHalfway };
        var conversation = new ChatTurn(chatModels, secrets, toolbox, guide, voice, settings, new FakeInstructions(), log, clock);

        conversation.Turn("What's in the news?");

        Assert.Equal(1, switchedOffHalfway.TimesAsked);                       // and NoSearch was not asked either
    }

    [Fact]
    public void The_checks_are_about_the_voice_and_not_about_an_ai_or_the_microphone()
    {
        var pushToTalk = new PushToTalk(settings, new FakeKeyboard(), new FakeMicrophones(), new FakeBeeper(), voiceChat, log, clock);
        var checks = new ReadyToFlyChecks(guide, new FakeDataFiles(), pushToTalk, new NoToolUse(), settings, secrets, voiceChat);
        voiceChat.Step();

        Assert.Equal(["Your settings", "MSFS", "Map", "Wikipedia", "Borders", "Voice"], checks.Run().Select(check => check.Name));
        Assert.Equal(new CheckResult("Voice", true, "ready", ""), checks.Run()[^1]);

        voice.Problem = "no loudspeaker";
        Assert.Equal((false, "no loudspeaker"), (checks.Run()[^1].Ok, checks.Run()[^1].Detail));

        settings.Current = settings.Current with { UseAi = true };
        Assert.Equal(["Talk", "AI"], checks.Run().Select(check => check.Name).TakeLast(2));

        settings.Current = settings.Current with { GuideMode = "desktop" };
        Assert.Equal(["Talk", "Claude Desktop"], checks.Run().Select(check => check.Name).TakeLast(2));
    }

    [Fact]
    public void With_all_data_there_the_checks_show_its_version_and_the_lookups()
    {
        var pushToTalk = new PushToTalk(settings, new FakeKeyboard(), new FakeMicrophones(), new FakeBeeper(), voiceChat, log, clock);
        var checks = new ReadyToFlyChecks(guide, new FakeDataFiles { AreThere = true }, pushToTalk, new NoToolUse(), settings, secrets, voiceChat);

        var results = checks.Run();

        Assert.Equal(new CheckResult("Map", true, "version 2026-12-28", ""), results.Single(check => check.Name == "Map"));
        Assert.Contains(results, check => check.Name == "Lookups");
    }

    [Fact]
    public void Without_a_flight_yet_there_is_nothing_to_repair()
    {
        var pushToTalk = new PushToTalk(settings, new FakeKeyboard(), new FakeMicrophones(), new FakeBeeper(), voiceChat, log, clock);
        var checks = new ReadyToFlyChecks(guide, new FakeDataFiles(), pushToTalk, new NoToolUse(), settings, secrets, voiceChat);
        guide.Current = guide.Current with { Status = "sim not running" };

        Assert.Equal(new CheckResult("MSFS", null, "sim not running", "Start a flight"), checks.Run().Single(check => check.Name == "MSFS"));
    }

    /// <summary>Asks for a web search, while the pilot switches AI off on the page.</summary>
    private sealed class SwitchesAiOff(FakeSettings settings) : IChatModel
    {
        public int TimesAsked { get; private set; }

        public ChatReply Ask(string apiKey, ChatRequest request, Action<string> onText)
        {
            TimesAsked++;
            settings.Current = settings.Current with { UseAi = false };
            return new ChatReply([new ToolCall("1", "web_search", new() { ["query"] = "news" })], "tool_use", 0, new object());
        }
    }

    private sealed class NoToolUse : IDesktopToolUse
    {
        public void NoteStarted()
        {
        }

        public void NoteUsed()
        {
        }

        public ToolUseTimes Seen() => new(null, null);
    }
}
