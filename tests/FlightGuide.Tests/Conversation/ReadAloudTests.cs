using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Conversation;

/// <summary>Reading a section of a Wikipedia article aloud, and what the pilot or the guide does in the meantime.</summary>
public class ReadAloudTests
{
    private const string Zeist = "https://en.wikipedia.org/wiki/Zeist";

    private static readonly MapMarker OldMill = new("Old Mill", "windmill", MarkerLists.Around, "mills", Wikipedia: true, 52.09, 5.10);

    private readonly FakeSettings settings = new() { Current = new GuideSettings { GuideMode = "api", PttKey = "F12", SpeaksUp = false } };
    private readonly FakeSecretStore secrets = new();
    private readonly QueueVoice voice = new();
    private readonly FakeEars ears = new();
    private readonly FakeRecorder recorder = new();
    private readonly FakeTourGuide guide = new();
    private readonly FakeClock clock = new();
    private readonly VoiceChat voiceChat;

    public ReadAloudTests()
    {
        secrets.Keys["CLAUDE_API_KEY"] = "sk-test";
        var log = new ActivityLog(clock, new ListLogWriter());
        var claude = new FakeClaude(Streams.Text("An answer."), Streams.Text("Another answer."));
        var toolbox = new ApiTools(new FakeLookAndFind(), new NoSearch(), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        var conversation = new ChatTurn(claude.AsChatModels(), secrets, toolbox, guide, voice, settings, new FakeInstructions(), log, clock);
        voiceChat = new VoiceChat(
            settings, secrets, guide, conversation, new ArticleReader(conversation, guide, voice), ears, voice, recorder,
            new VoiceChatStatus(), log, clock);
        voiceChat.Step();
    }

    private SectionBeingRead? Reading => voiceChat.State().Voice.Reading;

    private bool ReadHistory() => voiceChat.ReadAloud(new SectionBeingRead(Zeist, "History#0"), "History", "Zeist is old. Very old.");

    private bool ReadIntroduction() => voiceChat.ReadAloud(new SectionBeingRead(Zeist, "#0"), "", "Zeist is a town.");

    [Fact]
    public void One_section_is_read_until_its_end()
    {
        Assert.True(ReadHistory());

        Assert.Equal(["History", "Zeist is old.", "Very old."], voice.Waiting);
        Assert.Equal(new SectionBeingRead(Zeist, "History#0"), Reading);

        voice.SayNext();
        voice.SayNext();
        Assert.NotNull(Reading);
        voice.SayNext();
        Assert.Null(Reading);
    }

    [Fact]
    public void Another_section_takes_over()
    {
        ReadHistory();

        ReadIntroduction();

        Assert.Equal(["Zeist is a town."], voice.Waiting);
        Assert.Equal("#0", Reading?.Section);
    }

    [Fact]
    public void Stop_ends_the_reading_but_never_cuts_off_the_guide()
    {
        ReadHistory();

        voiceChat.StopReading();

        Assert.Empty(voice.Waiting);
        Assert.Null(Reading);

        voice.Say("The guide says something.");
        voiceChat.StopReading();
        Assert.Equal(["The guide says something."], voice.Waiting);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_question_at_any_sentence_ends_the_reading_and_only_the_answer_is_said(int sentencesSaid)
    {
        ReadHistory();
        for (var i = 0; i < sentencesSaid; i++)
        {
            voice.SayNext();
        }

        voiceChat.Press();
        Assert.Empty(voice.Waiting);
        Assert.Null(Reading);
        voiceChat.Release();
        voiceChat.Step();

        Assert.Equal(["An answer."], voice.Waiting);
        Assert.Null(Reading);
    }

    [Fact]
    public void A_tap_on_the_key_only_stops_the_reading()
    {
        recorder.Seconds = 0.2;
        ReadHistory();

        voiceChat.Press();
        voiceChat.Release();
        voiceChat.Step();

        Assert.Empty(voice.Waiting);
        Assert.Null(Reading);
    }

    [Fact]
    public void Nothing_is_read_while_the_pilot_talks()
    {
        voiceChat.Press();

        Assert.False(ReadHistory());

        Assert.Empty(voice.Waiting);
        voiceChat.Release();
        voiceChat.Step();
        Assert.Equal(["An answer."], voice.Waiting);
    }

    [Fact]
    public void The_key_at_the_very_moment_that_reading_starts_always_wins()
    {
        recorder.Seconds = 0;
        for (var i = 0; i < 2000; i++)
        {
            Parallel.Invoke(() => ReadHistory(), voiceChat.Press);

            Assert.Empty(voice.Waiting);
            Assert.Null(Reading);
            voiceChat.Release();
        }
    }

    [Fact]
    public void Reading_goes_before_a_question_that_is_still_being_understood()
    {
        ears.WhileTranscribing = () => ReadIntroduction();
        voiceChat.Press();
        voiceChat.Release();

        voiceChat.Step();

        Assert.Equal(["Zeist is a town."], voice.Waiting);
    }

    [Fact]
    public void Between_telling_about_a_place_and_reading_the_latest_button_counts()
    {
        voiceChat.TellAbout(OldMill);
        ReadIntroduction();
        voiceChat.Step();
        Assert.Equal(["Zeist is a town."], voice.Waiting);

        voiceChat.TellAbout(OldMill);
        Assert.Null(Reading);
        voiceChat.Step();
        Assert.StartsWith("Old Mill is", voice.Waiting[0]);
    }

    [Fact]
    public void The_guide_does_not_speak_up_while_it_reads_and_its_pause_starts_after()
    {
        settings.Current = settings.Current with { SpeaksUp = true };
        ReadIntroduction();
        clock.Advance(1);

        voiceChat.Step();

        Assert.Equal(["Zeist is a town."], voice.Waiting);
        Assert.Equal([null], guide.Talked);
    }

    [Fact]
    public void The_reading_goes_on_during_the_flight_and_ends_with_it()
    {
        ReadHistory();
        clock.Advance(1);
        voiceChat.Step();
        Assert.NotNull(Reading);

        guide.Current = guide.Current with { Status = "sim not running" };
        clock.Advance(1);
        voiceChat.Step();

        Assert.Empty(voice.Waiting);
        Assert.Null(Reading);
    }

    [Fact]
    public void Nothing_is_read_without_a_voice_or_when_Claude_Desktop_is_the_guide()
    {
        voice.Problem = "the voice could not start";
        Assert.False(ReadHistory());
        voice.Problem = null;

        settings.Current = settings.Current with { GuideMode = "desktop" };
        Assert.False(ReadHistory());
        Assert.Empty(voice.Waiting);
    }

    /// <summary>A voice that keeps what it still has to say, like the real one.</summary>
    private sealed class QueueVoice : ITextToSpeech
    {
        private readonly List<string> waiting = [];

        public IReadOnlyList<string> Waiting => waiting;

        public bool IsReady => true;

        public string? Problem { get; set; }

        public bool IsBusy => waiting.Count > 0;

        public int SentencesToSay => waiting.Count;

        public SpokenSentence? LatestSentence => null;

        public DateTimeOffset? FirstSoundAt => null;

        public void Load()
        {
        }

        public void Say(string sentence) => waiting.Add(sentence);

        public void Stop() => waiting.Clear();

        public void SayNext() => waiting.RemoveAt(0);

        public void ForgetFirstSound()
        {
        }
    }
}
