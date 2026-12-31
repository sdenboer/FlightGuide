using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Conversation;

/// <summary>The push-to-talk key in API mode: record while held, then the guide answers. And the guide speaking up by itself.</summary>
public class VoiceChatTests
{
    private static readonly MapMarker OldMill = new("Old Mill", "windmill", MarkerLists.Around, "mills", Wikipedia: true, 52.09, 5.10);

    private readonly FakeSettings settings = new() { Current = new GuideSettings { GuideMode = "api", PttKey = "F12", SpeaksUp = false } };
    private readonly FakeSecretStore secrets = new();
    private readonly FakeVoice voice = new();
    private readonly FakeEars ears = new();
    private readonly FakeRecorder recorder = new();
    private readonly FakeTourGuide guide = new();
    private readonly FakeClock clock = new();
    private readonly VoiceChatStatus session = new();
    private readonly ListLogWriter logLines = new();
    private FakeClaude claude;
    private readonly VoiceChat voiceChat;

    public VoiceChatTests()
    {
        secrets.Keys["CLAUDE_API_KEY"] = "sk-test";
        claude = new FakeClaude(Enumerable.Range(0, 5).Select(index => (IEnumerable<string>)Streams.Text($"Hello Sven {index}.")).ToArray());
        var log = new ActivityLog(clock, logLines);
        var toolbox = new ApiTools(new FakeLookAndFind(), new NoSearch(), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        var conversation = new ChatTurn(claude.AsChatModels(), secrets, toolbox, guide, voice, settings, new FakeInstructions(), log, clock);
        voiceChat = new VoiceChat(settings, secrets, guide, conversation, new ArticleReader(conversation, guide, voice), ears, voice, recorder, session, log, clock);
    }

    [Fact]
    public void Press_record_release_answer()
    {
        voiceChat.Step();
        Assert.True(voiceChat.IsListening());

        voiceChat.Press();
        voiceChat.Release();
        voiceChat.Step();

        Assert.Equal([Speaker.You, Speaker.Guide], voiceChat.State().Conversation.Select(line => line.Who));
        Assert.Equal(["What's that?", "Hello Sven 0."], voiceChat.State().Conversation.Select(line => line.Text));
        Assert.Equal(["Hello Sven 0."], voice.Said);
    }

    [Fact]
    public void The_page_shows_plain_names_while_the_voice_and_Claude_keep_the_pronunciation()
    {
        var marked = "That's [Utrecht](/ˈytrɛxt/).";
        claude = new FakeClaude(Streams.Text(marked), Streams.Text("Yes."));
        var log = new ActivityLog(clock, logLines);
        var toolbox = new ApiTools(new FakeLookAndFind(), new NoSearch(), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        var conversation = new ChatTurn(claude.AsChatModels(), secrets, toolbox, guide, voice, settings, new FakeInstructions(), log, clock);
        var api = new VoiceChat(settings, secrets, guide, conversation, new ArticleReader(conversation, guide, voice), ears, voice, recorder, session, log, clock);
        api.Step();

        foreach (var _ in new[] { 1, 2 })
        {
            api.Press();
            api.Release();
            api.Step();
        }

        Assert.Equal("That's Utrecht.", api.State().Conversation.First(line => line.Who == Speaker.Guide).Text);
        Assert.Equal(marked, voice.Said[0]);
        Assert.Contains(claude.Sent[1]["messages"]!.AsArray(), message => (string?)message!["content"] == marked);
    }

    [Fact]
    public void Pressing_the_key_cuts_the_guide_off_and_records_on_the_chosen_microphone()
    {
        settings.Current = settings.Current with { MicName = "Headset" };
        voiceChat.Step();

        voiceChat.Press();

        Assert.Equal(1, voice.Stops);
        Assert.Equal("Headset", recorder.Microphone);
    }

    [Fact]
    public void Letting_go_without_pressing_records_nothing()
    {
        voiceChat.Step();

        voiceChat.Release();
        voiceChat.Step();

        Assert.Empty(claude.Sent);
    }

    [Fact]
    public void A_tap_on_the_key_gets_no_answer()
    {
        recorder.Seconds = 0.2;
        voiceChat.Step();

        voiceChat.Press();
        voiceChat.Release();
        voiceChat.Step();

        Assert.Empty(claude.Sent);
        Assert.Empty(voiceChat.State().Conversation);
        Assert.Empty(voice.Said);
    }

    [Fact]
    public void Without_a_flight_the_key_gets_one_fixed_sentence_and_no_call()
    {
        guide.Current = GuideBook.WithoutFlight("sim not running", "12:00:00");
        voiceChat.Step();

        voiceChat.Press();
        voiceChat.Release();
        voiceChat.Step();

        Assert.Equal(["Let's get in the plane first, then we'll talk."], voice.Said);
        Assert.Equal("No flight yet", voiceChat.State().Problem);
        Assert.Empty(claude.Sent);
        Assert.Empty(voiceChat.State().Conversation);
    }

    [Fact]
    public void Speech_that_is_not_understood_gets_an_apology_and_no_call()
    {
        ears.Heard = "";
        voiceChat.Step();

        voiceChat.Press();
        voiceChat.Release();
        voiceChat.Step();

        Assert.Equal(["Sorry, I didn't catch that."], voice.Said);
        Assert.Equal("Didn't catch that", voiceChat.State().Problem);
        Assert.Empty(claude.Sent);
        Assert.Empty(voiceChat.State().Conversation);
    }

    [Fact]
    public void Pressing_the_key_again_while_Whisper_works_leaves_the_first_question_unanswered()
    {
        voiceChat.Step();
        voiceChat.Press();
        voiceChat.Release();
        ears.WhileTranscribing = voiceChat.Press;

        voiceChat.Step();

        Assert.Empty(claude.Sent);
        Assert.Empty(voice.Said);

        ears.WhileTranscribing = null;
        voiceChat.Release();
        voiceChat.Step();

        Assert.Equal(["Hello Sven 0."], voice.Said);
    }

    [Fact]
    public void Pressing_the_key_while_a_place_is_picked_keeps_the_guide_silent()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        guide.WhilePicking = voiceChat.Press;

        voiceChat.Step();

        Assert.Empty(voice.Said);
        Assert.Empty(guide.Told);
    }

    [Fact]
    public void Without_a_microphone_the_guide_still_speaks_up()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        recorder.Failure = new InvalidOperationException("no microphone");
        Assert.Throws<InvalidOperationException>(voiceChat.Press);

        voiceChat.Release();
        voiceChat.Step();

        Assert.Equal(["On your left: Dom Tower.", "Hello Sven 0."], voice.Said);
    }

    [Fact]
    public void Whisper_is_given_the_place_names_from_the_guide_book()
    {
        voiceChat.Step();

        voiceChat.Press();
        voiceChat.Release();
        voiceChat.Step();

        Assert.Equal("Dom Tower", ears.Hint);
    }

    [Fact]
    public void The_log_tells_how_long_the_answer_took()
    {
        voiceChat.Step();
        voiceChat.Press();
        clock.Advance(2);
        voiceChat.Release();
        clock.Advance(1.5);

        voiceChat.Step();

        Assert.Contains(logLines.Details, line => line.Contains("answer: heard in 1.5 s, first words after "));
    }

    [Fact]
    public void What_is_said_is_only_in_the_conversation_part_of_the_log()
    {
        voiceChat.Step();
        voiceChat.Press();
        voiceChat.Release();
        voiceChat.Step();

        Assert.Contains(logLines.Conversation, line => line.Contains("heard: 'What's that?'"));
        Assert.Contains(logLines.Conversation, line => line.Contains("Hello Sven 0."));
        Assert.DoesNotContain(logLines.Lines.Concat(logLines.Details), line => line.Contains("What's that?") || line.Contains("Hello Sven"));
    }

    [Fact]
    public void The_log_tells_when_the_answer_was_heard_once_the_voice_has_started()
    {
        voiceChat.Step();
        voiceChat.Press();
        voiceChat.Release();
        voice.IsBusy = true;
        voiceChat.Step();
        clock.Advance(2.5);
        voice.FirstSoundAt = clock.Now;

        voiceChat.Step();
        voiceChat.Step();

        Assert.Single(logLines.Details, line => line.Contains("answer: first sound 2.5 s after you let go of the key"));
    }

    [Theory]
    [InlineData("desktop", "off")]
    [InlineData("api", "ready")]
    public void It_listens_only_in_api_mode(string mode, string status)
    {
        settings.Current = settings.Current with { GuideMode = mode };

        voiceChat.Step();

        Assert.Equal(status, voiceChat.State().Status.Text);
        Assert.Equal(mode == "api", voiceChat.IsListening());
    }

    [Fact]
    public void Without_a_key_it_says_what_is_missing()
    {
        secrets.Keys["CLAUDE_API_KEY"] = "";

        voiceChat.Step();

        Assert.Equal("No Claude key", voiceChat.State().Status.Text);
        Assert.False(voiceChat.IsListening());
    }

    [Fact]
    public void Without_a_push_to_talk_key_the_button_on_a_place_still_works()
    {
        settings.Current = settings.Current with { PttKey = "" };
        voiceChat.Step();

        Assert.True(voiceChat.TellAbout(OldMill));
        voiceChat.Step();

        Assert.Equal("Old Mill", Assert.Single(guide.Told).Places[0].Name);
    }

    [Fact]
    public void The_speech_models_are_loaded_first()
    {
        ears.IsReady = false;
        voice.IsReady = false;

        voiceChat.Step();

        Assert.True(ears.IsReady && voice.IsReady);
    }

    [Fact]
    public void A_problem_with_Claude_shows_on_the_page_and_in_the_log_and_the_guide_tries_again_later()
    {
        claude = new FakeClaude(ThrowingAnswer());
        var failing = Build(claude);
        failing.Step();
        failing.Press();
        failing.Release();

        var wait = failing.Step();

        Assert.Equal("AI refuses your key", failing.State().Status.Text);
        Assert.Contains("Tour guide (API): Claude API 401: invalid x-api-key", logLines.Lines.Single());
        Assert.Equal(TimeSpan.FromSeconds(3), wait);
    }

    [Fact]
    public void A_refused_key_stays_refused_until_there_is_another_one()
    {
        var failing = Build(new FakeClaude(ThrowingAnswer()));
        Ask(failing);
        failing.Step();
        failing.Press();
        Assert.True(failing.IsKeyRefused());

        secrets.Keys["CLAUDE_API_KEY"] = "sk-new";
        Assert.False(failing.IsKeyRefused());
    }

    [Fact]
    public void Speech_that_does_not_load_shows_no_technical_text()
    {
        ears.IsReady = false;
        ears.LoadFailure = new InvalidOperationException("ggml: bad magic");

        voiceChat.Step();

        Assert.Equal("Speech does not load, see Log", voiceChat.State().Status.Text);
        Assert.Contains("ggml: bad magic", logLines.Lines[0]);
    }

    public static TheoryData<Exception, string, string> Failures => new()
    {
        { new ChatModelException("Gemini", 429, "quota"), "Sorry, the AI's limit is reached. Try again later.", "AI limit reached" },
        { new ChatModelException("Gemini", 400, "bad key", isKeyRefused: true), "Sorry, the AI refuses your key. Check it in the settings.", "AI refuses your key" },
        { new ChatModelException("Gemini", 400, "bad question"), "Sorry, something went wrong. Please ask again.", "Something went wrong" },
        { new ChatNotReachableException("Gemini", new HttpRequestException("no such host")), "Sorry, I can't reach the AI. Check your internet connection.", "No connection to the AI" },
        { new TimeoutException("silence"), "Sorry, I can't reach the AI. Check your internet connection.", "No connection to the AI" },
        { new ChatModelException("Gemini", 500, "broken"), "Sorry, something went wrong. Please ask again.", "Something went wrong" },
        { new InvalidOperationException("a bug"), "Sorry, something went wrong. Please ask again.", "Something went wrong" },
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public void A_question_that_fails_gets_a_spoken_reason_and_a_short_one_for_the_panel(Exception problem, string spoken, string shown)
    {
        var failing = Build(new FakeClaude(Throwing(problem), Throwing(problem)));
        Ask(failing);

        failing.Step();

        Assert.Equal([spoken], voice.Said);
        Assert.Equal(shown, failing.State().Problem);
    }

    [Fact]
    public void An_AI_that_is_busy_is_asked_once_more()
    {
        var busy = new FakeClaude(Throwing(new ChatModelException("Claude", 529, "overloaded")), Streams.Text("A castle."));
        var chat = Build(busy);
        Ask(chat);
        var askedAt = clock.Now;

        chat.Step();

        Assert.Equal(["A castle."], voice.Said);
        Assert.Null(chat.State().Problem);
        Assert.Equal(TimeSpan.FromSeconds(1), clock.Now - askedAt);
        Assert.Contains(logLines.Lines, line => line.Contains("asking once more, because of Claude API 529: overloaded"));
    }

    [Theory]
    [InlineData(429)]
    [InlineData(400)]
    public void An_AI_that_refuses_is_not_asked_again(int status)
    {
        var refusing = new FakeClaude(Throwing(new ChatModelException("Claude", status, "no")), Streams.Text("A castle."));
        var chat = Build(refusing);
        Ask(chat);

        chat.Step();

        Assert.Single(refusing.Sent);
    }

    [Fact]
    public void A_voice_that_could_not_start_is_tried_again_every_minute()
    {
        voice.IsReady = false;
        voice.Problem = "no download";
        voiceChat.Step();
        clock.Advance(59);
        voiceChat.Step();
        Assert.Equal(1, voice.Loads);

        clock.Advance(1);
        voiceChat.Step();
        voiceChat.Step();

        Assert.Equal(2, voice.Loads);
    }

    [Fact]
    public void An_empty_answer_to_a_question_is_a_failure_too()
    {
        var empty = Build(new FakeClaude(Streams.Text("")));
        Ask(empty);

        empty.Step();

        Assert.Equal(["Sorry, something went wrong. Please ask again."], voice.Said);
        Assert.Equal("Something went wrong", empty.State().Problem);
        Assert.Equal(VoiceChatStatus.EmptyAnswer, empty.State().Conversation[^1].Text);
    }

    [Fact]
    public void An_answer_that_is_empty_because_the_pilot_cut_it_off_is_no_failure()
    {
        VoiceChat? interrupted = null;
        interrupted = Build(new FakeClaude(PressedWhileAnswering()));
        Ask(interrupted);

        interrupted.Step();

        Assert.Empty(voice.Said);
        Assert.Null(interrupted.State().Problem);

        IEnumerable<string> PressedWhileAnswering()
        {
            interrupted!.Press();
            foreach (var line in Streams.Text("Too late."))
            {
                yield return line;
            }
        }
    }

    [Fact]
    public void A_story_without_words_is_no_failure()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Unknown Mill"));
        var quiet = Build(new FakeClaude(Streams.Text("")));

        quiet.Step();

        Assert.Empty(voice.Said);
        Assert.Null(quiet.State().Problem);
    }

    [Fact]
    public void The_reason_is_shown_until_the_key_is_pressed_or_the_guide_has_something_to_say()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        var failing = Build(new FakeClaude(ThrowingAnswer(), Streams.Text("Look left."), ThrowingAnswer()));
        Ask(failing);
        failing.Step();
        Assert.NotNull(failing.State().Problem);

        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        clock.Advance(3);
        failing.Step();
        Assert.Null(failing.State().Problem);

        Ask(failing);
        failing.Step();
        Assert.NotNull(failing.State().Problem);
        failing.Press();
        Assert.Null(failing.State().Problem);
    }

    [Fact]
    public void The_reason_goes_when_the_guide_moves_to_Claude_Desktop()
    {
        var failing = Build(new FakeClaude(ThrowingAnswer()));
        Ask(failing);
        failing.Step();

        settings.Current = settings.Current with { GuideMode = "desktop" };
        failing.Step();

        Assert.Null(failing.State().Problem);
    }

    [Fact]
    public void A_failed_story_that_nobody_asked_for_is_only_shown()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        var failing = Build(new FakeClaude(ThrowingAnswer()));

        failing.Step();

        Assert.Empty(voice.Said);
        Assert.Equal("AI refuses your key", failing.State().Problem);
    }

    [Fact]
    public void A_press_right_after_a_problem_is_answered()
    {
        var failing = Build(new FakeClaude(ThrowingAnswer(), Streams.Text("Look left.")));
        Ask(failing);
        failing.Step();
        Assert.True(failing.IsListening());

        Ask(failing);
        clock.Advance(3);
        failing.Step();

        Assert.Equal("Look left.", voice.Said[^1]);
    }

    [Fact]
    public void It_does_not_listen_when_the_speech_models_cannot_be_loaded()
    {
        ears.IsReady = false;
        ears.LoadFailure = new HttpRequestException("no download");

        voiceChat.Step();

        Assert.False(voiceChat.IsListening());
        Assert.Null(voiceChat.State().Problem);
        Assert.Empty(voice.Said);
    }

    [Fact]
    public void A_question_that_fails_after_the_key_is_pressed_again_is_not_talked_through()
    {
        var failing = Build(new FakeClaude(ThrowingAnswer()));
        Ask(failing);
        ears.WhileTranscribing = () =>
        {
            failing.Press();
            throw new InvalidOperationException("Whisper broke");
        };

        failing.Step();

        Assert.Empty(voice.Said);
    }

    [Fact]
    public void A_voice_that_could_not_start_is_not_asked_to_tell_the_reason()
    {
        voice.Problem = "the voice could not start";
        var failing = Build(new FakeClaude(ThrowingAnswer()));
        Ask(failing);

        failing.Step();

        Assert.Empty(voice.Said);
        Assert.Equal("AI refuses your key", failing.State().Problem);
    }

    [Fact]
    public void A_voice_that_breaks_does_not_stop_the_guide()
    {
        voice.Failure = new InvalidOperationException("the voice broke");
        Ask(voiceChat);

        Assert.Equal(TimeSpan.FromSeconds(3), voiceChat.Step());

        voice.Failure = null;
        Assert.Equal(TimeSpan.FromMilliseconds(50), voiceChat.Step());
        Assert.Empty(voice.Said);                                                  // the question is not asked again
    }

    private static void Ask(VoiceChat chat)
    {
        if (!chat.IsListening())
        {
            chat.Step();
        }

        chat.Press();
        chat.Release();
    }

    [Fact]
    public void The_guide_speaks_up_about_the_place_that_flightguide_picked()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));

        voiceChat.Step();

        Assert.Equal(["On your left: Dom Tower.", "Hello Sven 0."], voice.Said);
        Assert.Equal(Speaker.Guide, Assert.Single(voiceChat.State().Conversation).Who);
        Assert.Equal("Dom Tower", Assert.Single(guide.Told).Places[0].Name);
        Assert.Equal(guide.Told[0], Assert.Single(guide.Talked));
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 1)]
    [InlineData(false, false, 0)]
    public void It_looks_for_something_to_tell_with_sights_or_stories_on(bool sights, bool stories, int timesAsked)
    {
        settings.Current = settings.Current with { SpeaksUp = sights, Stories = stories };

        voiceChat.Step();

        Assert.Equal(timesAsked, guide.TimesAsked);
    }

    [Fact]
    public void A_story_that_waits_for_its_text_does_not_hold_up_an_answer()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        var places = new FakePlaceStore();
        places.Add(new Place("wiki:Nijkerk", "Nijkerk", "Wikipedia city", PlaceSource.Wikipedia, null, [new LatLon(52.2, 5.5)], HasWikipediaArticle: true, Language: "en"));
        var log = new ActivityLog(clock, logLines);
        var facts = new PlaceFacts(guide, places, new FakeArticleTexts(), settings, log, clock);
        var toolbox = new ApiTools(new FakeLookAndFind(), new NoSearch(), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        var conversation = new ChatTurn(claude.AsChatModels(), secrets, toolbox, guide, voice, settings, new FakeInstructions(), log, clock, facts: facts);
        var chat = new VoiceChat(settings, secrets, guide, conversation, new ArticleReader(conversation, guide, voice), ears, voice, recorder, session, log, clock);
        guide.Stories.Enqueue(new Story([new ListedPlace { Name = "Nijkerk", DistNm = 3 }], IsFiller: true));

        chat.Step();
        Assert.Empty(claude.Sent);                                            // the text is not here yet
        Assert.Empty(guide.Told);

        Ask(chat);
        chat.Step();
        Assert.Equal([Speaker.You, Speaker.Guide], chat.State().Conversation.Select(line => line.Who));

        facts.Step();
        clock.Advance(1);
        chat.Step();
        Assert.Equal("Nijkerk", Assert.Single(guide.Told).Places[0].Name);
        Assert.Contains("About Nijkerk.", claude.Sent[1].ToJsonString());
    }

    [Fact]
    public void It_looks_for_a_place_once_a_second()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        for (var step = 0; step < 41; step++)                                 // every 50 ms, for two seconds
        {
            voiceChat.Step();
            clock.Advance(0.05);
        }

        Assert.Equal(3, guide.TimesAsked);
    }

    [Fact]
    public void The_guide_does_not_speak_up_while_someone_talks_or_when_it_is_switched_off()
    {
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        voiceChat.Step();                                                         // off
        settings.Current = settings.Current with { SpeaksUp = true };
        clock.Advance(1);
        voice.IsBusy = true;
        voiceChat.Step();
        clock.Advance(1);
        voice.IsBusy = false;
        voiceChat.Press();
        voiceChat.Step();

        Assert.Empty(claude.Sent);
        Assert.Empty(guide.Told);
    }

    [Fact]
    public void The_pause_starts_when_the_voice_has_finished()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        voiceChat.Step();
        voice.IsBusy = true;
        clock.Advance(1);
        voiceChat.Step();
        voice.IsBusy = false;
        clock.Advance(1);
        voiceChat.Step();

        Assert.Equal([guide.Told[0], guide.Told[0]], guide.Talked);           // when it began, and while it was still talking
    }

    [Fact]
    public void The_panel_shows_what_the_guide_tells_until_half_a_minute_after_the_last_word()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        Assert.Null(voiceChat.State().Voice.Telling);

        voice.IsBusy = true;
        voiceChat.Step();
        Assert.Null(voiceChat.State().Voice.Telling);                          // busy with something else
        voice.IsBusy = false;
        clock.Advance(1);
        voiceChat.Step();
        voice.IsBusy = true;
        clock.Advance(60);
        voiceChat.Step();
        Assert.Equal("Dom Tower", voiceChat.State().Voice.Telling?.Place.Name);

        voice.IsBusy = false;
        clock.Advance(30);
        voiceChat.Step();
        Assert.Equal("Dom Tower", voiceChat.State().Voice.Telling?.Place.Name);

        clock.Advance(1);
        Assert.Null(voiceChat.State().Voice.Telling);
    }

    [Fact]
    public void The_panel_stops_showing_it_at_once_when_you_ask_something()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        voiceChat.Step();
        Assert.NotNull(voiceChat.State().Voice.Telling);

        voiceChat.Press();
        Assert.Null(voiceChat.State().Voice.Telling);

        voiceChat.Release();
        voiceChat.Step();
        Assert.Null(voiceChat.State().Voice.Telling);
    }

    [Fact]
    public void The_quiet_key_stops_the_guide_and_the_next_press_starts_the_pauses_again()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        voiceChat.Step();
        var stopsBefore = voice.Stops;

        voiceChat.SwitchQuiet();
        Assert.Equal(stopsBefore + 1, voice.Stops);
        Assert.True(voiceChat.State().Voice.IsQuiet);
        Assert.Null(voiceChat.State().Voice.Telling);

        var timesAsked = guide.TimesAsked;
        clock.Advance(1);
        voiceChat.Step();
        Assert.Equal(timesAsked, guide.TimesAsked);

        voiceChat.SwitchQuiet();
        Assert.False(voiceChat.State().Voice.IsQuiet);
        Assert.Null(guide.Talked[^1]);                                         // as after an answer: the pauses start now
        clock.Advance(1);
        voiceChat.Step();
        Assert.Equal(timesAsked + 1, guide.TimesAsked);
        Assert.True(settings.Current.SpeaksUp);
    }

    [Fact]
    public void A_sight_that_the_quiet_key_drops_does_not_count_as_told()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        guide.WhilePicking = voiceChat.SwitchQuiet;

        voiceChat.Step();

        Assert.Empty(voice.Said);
        Assert.Empty(guide.Told);
    }

    [Fact]
    public void The_guide_still_answers_while_it_is_quiet()
    {
        voiceChat.SwitchQuiet();

        voiceChat.Press();
        voiceChat.Release();
        voiceChat.Step();

        Assert.Equal(["Hello Sven 0."], voice.Said);
    }

    [Fact]
    public void The_quiet_key_does_not_lose_a_question_that_waits_for_its_answer()
    {
        voiceChat.Press();
        voiceChat.Release();
        voiceChat.SwitchQuiet();
        voiceChat.Step();

        Assert.Equal(["Hello Sven 0."], voice.Said);
    }

    [Fact]
    public void A_commentary_key_works_with_the_switches_off_and_while_it_is_paused()
    {
        voiceChat.SwitchQuiet();
        voiceChat.Step();
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));

        voiceChat.TellNow(CommentaryType.All[1]);
        voiceChat.Step();

        Assert.Equal([CommentaryType.All[1]], guide.Asked);
        Assert.Equal("Dom Tower", Assert.Single(guide.Told).Places[0].Name);
        Assert.NotEmpty(voice.Said);
        Assert.True(voiceChat.State().Voice.IsQuiet);
    }

    [Fact]
    public void Pressing_a_commentary_key_twice_tells_one_and_once_you_hear_it_the_next_press_tells_another()
    {
        voiceChat.Step();
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Old Mill"));

        voiceChat.TellNow(CommentaryType.All[0]);
        voiceChat.TellNow(CommentaryType.All[2]);
        voiceChat.Step();
        voice.IsBusy = true;                                       // still making the sound
        voiceChat.TellNow(CommentaryType.All[2]);
        voiceChat.Step();
        Assert.Equal([CommentaryType.All[0]], guide.Asked);

        voice.FirstSoundAt = clock.Now;
        voiceChat.TellNow(CommentaryType.All[2]);
        voiceChat.Step();
        Assert.Equal([CommentaryType.All[0], CommentaryType.All[2]], guide.Asked);
        Assert.Equal(["Dom Tower", "Old Mill"], guide.Told.Select(story => story.Places[0].Name));
    }

    [Fact]
    public void Without_anything_to_tell_the_guide_says_so()
    {
        voiceChat.Step();

        voiceChat.TellNow(CommentaryType.All[0]);
        voiceChat.Step();
        voiceChat.Step();

        Assert.Equal(["Sorry, I have nothing to tell right now."], voice.Said);
        Assert.Single(guide.Asked);
    }

    [Fact]
    public void In_Claude_Desktop_a_commentary_key_does_nothing()
    {
        voiceChat.Step();
        settings.Current = settings.Current with { GuideMode = "desktop" };

        voiceChat.TellNow(CommentaryType.All[0]);
        settings.Current = settings.Current with { GuideMode = "api" };
        voiceChat.Step();

        Assert.Empty(guide.Asked);
    }

    /// <summary>A chat that has just begun a story from the area.</summary>
    private VoiceChat TellingAStoryFromTheArea()
    {
        settings.Current = settings.Current with { Stories = true };
        var log = new ActivityLog(clock, logLines);
        var facts = new PlaceFacts(guide, new FakePlaceStore(), new FakeArticleTexts(), settings, log, clock);
        var toolbox = new ApiTools(new FakeLookAndFind(), new NoSearch(), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        var conversation = new ChatTurn(claude.AsChatModels(), secrets, toolbox, guide, voice, settings, new FakeInstructions(), log, clock, facts: facts);
        var chat = new VoiceChat(settings, secrets, guide, conversation, new ArticleReader(conversation, guide, voice), ears, voice, recorder, session, log, clock);
        var chapter = new RegionChapter(new ArticleTitle("en", "Mountain fire"), PastArticle.Event, "It burned.");
        guide.Stories.Enqueue(new Story([new ListedPlace { Name = "Mountain fire" }], IsFiller: true, chapter, "Here's a story."));
        chat.Step();
        Assert.Single(guide.Talked);
        voice.IsBusy = true;
        ASecondLater(chat, sentencesToSay: 2);
        Assert.Empty(guide.Heard);
        return chat;
    }

    private void ASecondLater(VoiceChat chat, int sentencesToSay)
    {
        voice.SentencesToSay = sentencesToSay;
        clock.Advance(1);
        chat.Step();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void A_story_counts_as_heard_once_from_its_last_sentence_on(int sentencesToSay)
    {
        var chat = TellingAStoryFromTheArea();

        ASecondLater(chat, sentencesToSay);
        ASecondLater(chat, sentencesToSay: 0);

        Assert.Equal("Mountain fire", Assert.Single(guide.Heard).Article.Title);
    }

    [Fact]
    public void A_story_that_you_cut_off_does_not_count_as_heard()
    {
        var chat = TellingAStoryFromTheArea();

        chat.Press();
        chat.Release();
        ASecondLater(chat, sentencesToSay: 0);
        ASecondLater(chat, sentencesToSay: 0);

        Assert.Empty(guide.Heard);
    }

    [Fact]
    public void A_story_does_not_count_as_heard_when_the_voice_does_not_work()
    {
        var chat = TellingAStoryFromTheArea();

        voice.Problem = "no sound";
        ASecondLater(chat, sentencesToSay: 0);

        Assert.Empty(guide.Heard);
    }

    [Fact]
    public void An_answer_counts_for_the_pause_and_for_the_places_it_names()
    {
        voiceChat.Step();
        voiceChat.Press();
        voiceChat.Release();
        voiceChat.Step();

        Assert.Equal([null], guide.Talked);
        Assert.Equal(["Hello Sven 0."], guide.Answers);
    }

    [Fact]
    public void A_place_that_the_guide_skips_is_not_asked_again_and_the_next_one_need_not_wait()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        claude = new FakeClaude(Streams.Text("SKIP"), Streams.Text("Look left."));
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Unknown Mill"));
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        var quiet = Build(claude);
        quiet.Step();
        Assert.Equal("Unknown Mill", Assert.Single(guide.Told).Places[0].Name);
        Assert.Empty(guide.Talked);

        clock.Advance(1);
        quiet.Step();

        Assert.Equal(["On your left: Dom Tower.", "Look left."], voice.Said);
    }

    [Fact]
    public void A_place_that_you_flew_past_while_the_ai_was_thinking_is_not_told_and_not_marked_as_told()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        guide.IsPassed = true;

        voiceChat.Step();

        Assert.Empty(voice.Said);
        Assert.Empty(voiceChat.State().Conversation);
        Assert.Empty(guide.Told);
        Assert.Empty(guide.Talked);
    }

    [Fact]
    public void After_a_failed_call_the_place_is_asked_again_a_minute_later()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        guide.Stories.Enqueue(FakeTourGuide.StoryAbout("Dom Tower"));
        var failing = Build(new FakeClaude(ThrowingAnswer(), Streams.Text("Look left.")));
        Assert.Equal(TimeSpan.FromSeconds(3), failing.Step());
        Assert.Empty(guide.Told);

        clock.Advance(59);
        failing.Step();
        Assert.Empty(voice.Said);

        clock.Advance(1);
        failing.Step();

        Assert.Equal(["On your left: Dom Tower.", "Look left."], voice.Said);
        Assert.Single(guide.Told);
    }

    [Fact]
    public void The_button_on_a_place_cuts_the_guide_off_and_tells_about_that_place()
    {
        voiceChat.Step();

        Assert.True(voiceChat.TellAbout(OldMill));
        voiceChat.Step();

        Assert.Equal(1, voice.Stops);
        Assert.Equal(["Tell me about Old Mill.", "Old Mill is on the left, about 2 miles away. I don't have any information about it."], voiceChat.State().Conversation.Select(line => line.Text));
        Assert.Equal("Old Mill", Assert.Single(guide.Told).Places[0].Name);
        Assert.Equal([null], guide.Talked);
    }

    [Fact]
    public void The_pilots_voice_goes_before_a_waiting_click()
    {
        voiceChat.Step();
        voiceChat.TellAbout(OldMill);
        voiceChat.Press();
        voiceChat.Step();
        Assert.Empty(claude.Sent);                                                // the pilot is talking: the click waits
        voiceChat.Release();
        voiceChat.Step();
        voiceChat.Step();

        Assert.Equal(["What's that?", "Tell me about Old Mill."], voiceChat.State().Conversation.Where(line => line.Who == Speaker.You).Select(line => line.Text));
    }

    [Fact]
    public void Without_a_flight_the_button_costs_nothing()
    {
        voiceChat.Step();
        guide.Current = guide.Current with { Status = "sim not running" };
        voiceChat.TellAbout(OldMill);
        voiceChat.Step();

        Assert.Empty(claude.Sent);
    }

    [Fact]
    public void In_desktop_mode_the_button_does_nothing()
    {
        settings.Current = settings.Current with { GuideMode = "desktop" };
        voiceChat.Step();

        Assert.False(voiceChat.TellAbout(OldMill));
    }

    [Fact]
    public void Test_voice_says_the_dom_tower_first_and_then_the_guides_last_reply()
    {
        voiceChat.TestVoice();
        session.AddLine(Speaker.You, "What's that?", "12:00");
        session.AddLine(Speaker.Guide, "That is the Merwedekanaal.", "12:00");
        session.AddLine(Speaker.Guide, VoiceChatStatus.EmptyAnswer, "12:01");                     // an empty answer does not count

        voiceChat.TestVoice();

        Assert.Contains("Hi", voice.Said[0]);
        Assert.Equal("That is the Merwedekanaal.", voice.Said[1]);
    }

    [Fact]
    public void Test_voice_says_why_there_is_no_sound()
    {
        voice.Problem = "the voice could not start";

        var result = voiceChat.TestVoice();

        Assert.Equal((false, "the voice could not start"), (result.Ok, result.Message));
        Assert.Empty(voice.Said);
    }

    private static IEnumerable<string> ThrowingAnswer() => Throwing(new ChatModelException("Claude", 401, "invalid x-api-key", isKeyRefused: true));

    private static IEnumerable<string> Throwing(Exception problem)
    {
        throw problem;
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
    }

    private VoiceChat Build(FakeClaude fakeClaude)
    {
        var log = new ActivityLog(clock, logLines);
        var toolbox = new ApiTools(new FakeLookAndFind(), new NoSearch(), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        var conversation = new ChatTurn(fakeClaude.AsChatModels(), secrets, toolbox, guide, voice, settings, new FakeInstructions(), log, clock);
        return new VoiceChat(settings, secrets, guide, conversation, new ArticleReader(conversation, guide, voice), ears, voice, recorder, session, log, clock);
    }
}
