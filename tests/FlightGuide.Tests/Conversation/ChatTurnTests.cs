using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Conversation;

/// <summary>API mode: talking to Claude (with a pretend server), the tools and speaking up.</summary>
public class ChatTurnTests
{
    private readonly FakeSettings settings = new() { Current = new GuideSettings { GuideMode = "api" } };
    private readonly FakeSecretStore secrets = new();
    private readonly FakeVoice voice = new();
    private readonly FakeLookAndFind placeTools = new();
    private readonly FakeTourGuide guide = new();
    private readonly FakeClock clock = new();
    private readonly ListLogWriter logLines = new();

    public ChatTurnTests() => secrets.Keys["CLAUDE_API_KEY"] = "sk-test";

    private ChatTurn ConversationWith(FakeClaude claude, IWebSearchTransport? search = null, PlaceFacts? facts = null) =>
        ConversationWith(claude.AsChatModels(), search, facts);

    private ChatTurn ConversationWith(Dictionary<GuideAi, IChatModel> chatModels, IWebSearchTransport? search = null, PlaceFacts? facts = null)
    {
        var toolbox = new ApiTools(placeTools, search ?? new FakeSearch(""), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        var log = new ActivityLog(clock, logLines);
        return new ChatTurn(chatModels, secrets, toolbox, guide, voice, settings, new FakeInstructions(), log, clock, facts: facts);
    }

    /// <summary>The Dom Tower is around, and its Wikipedia text has been collected.</summary>
    private PlaceFacts FactsAboutTheDomTower()
    {
        var domTower = new Place(
            "wiki:1", "Dom Tower", "Wikipedia landmark", PlaceSource.Wikipedia, null, [new LatLon(52.09, 5.12)], HasWikipediaArticle: true, Language: "en");
        var places = new FakePlaceStore();
        places.Add(domTower);
        guide.Current = guide.Current with { Around = [new ListedPlace { Name = "Dom Tower", Wikipedia = true, DistNm = 1, Clock = 12 }] };
        var facts = new PlaceFacts(guide, places, new FakeArticleTexts(), settings, new ActivityLog(clock, logLines), clock);
        facts.Step();
        return facts;
    }

    [Fact]
    public void The_ai_knows_the_name_only_for_its_first_answer()
    {
        settings.Current = settings.Current with { PilotName = "Dana" };
        var claude = new FakeClaude(Streams.Text("Hi there, Dana. Good to have you."), Streams.Text("A tower."));
        var chat = ConversationWith(claude);

        var greeting = chat.Turn("Hi.");
        chat.Turn("What's that?");

        Assert.Equal("Hi there, Dana. Good to have you.", greeting);
        Assert.Contains("My name is Dana.", (string)claude.Sent[0]["system"]![0]!["text"]!);
        Assert.DoesNotContain("Dana", claude.Sent[1].ToJsonString());
        Assert.Equal("Hi there. Good to have you.", (string)claude.Sent[1]["messages"]![1]!["content"]!);
    }

    [Fact]
    public void The_wikipedia_texts_come_between_the_guide_book_and_the_question()
    {
        var claude = new FakeClaude(Streams.Text("A tower."), Streams.Text("Old."));
        var chat = ConversationWith(claude, facts: FactsAboutTheDomTower());

        chat.Turn("What's that?");
        chat.Turn("Tell me more");

        Assert.Contains("}\n\n[What you know]\nDom Tower: About Dom Tower.\n\n" + SourceNames.For(Prompts.OnlyFromTheTexts, isSassy: false) + "[I say]\nWhat's that?\n", (string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!);
        Assert.Equal("What's that?", (string)claude.Sent[1]["messages"]![0]!["content"]!);       // the texts are not remembered
    }

    [Fact]
    public void Without_sassy_the_guide_is_asked_as_before_and_does_not_think_first()
    {
        var claude = new FakeClaude(Streams.Text("A tower."));

        ConversationWith(claude).Turn("What's that?");

        var sent = claude.Sent[0];
        Assert.Equal("disabled", (string?)sent["thinking"]!["type"]);
        Assert.Null(sent["output_config"]);
        Assert.Equal(settings.Current.LongestAnswerTokens, (int)sent["max_tokens"]!);
        Assert.Contains("(Answer what I asked.", (string)sent["messages"]!.FromEnd(1)["content"]!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Only_the_sassy_guide_hears_of_a_guide_book_and_facts(bool isSassy)
    {
        settings.Current = settings.Current with { Sassy = isSassy };
        var claude = new FakeClaude(Streams.Text("A tower."));

        ConversationWith(claude, facts: FactsAboutTheDomTower()).Turn("What's behind us?");

        var sent = claude.Sent[0];
        var texts = sent["tools"]!.AsArray().Select(tool => (string)tool!["description"]!)
            .Append((string)sent["system"]![0]!["text"]!)
            .Append((string)sent["messages"]!.FromEnd(1)["content"]!);
        var everything = string.Join('\n', texts);
        Assert.Equal(isSassy, everything.Contains("guide book", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(isSassy, everything.Contains("[Facts]"));
        Assert.Equal(!isSassy, everything.Contains("[What you see]"));
        Assert.Equal(!isSassy, everything.Contains("[What you know]"));
    }

    [Fact]
    public void The_sassy_guide_gets_its_own_instructions_and_lines_and_may_think_first()
    {
        settings.Current = settings.Current with { Sassy = true };
        var claude = new FakeClaude(Streams.Text("A tower, sadly."));

        ConversationWith(claude, facts: FactsAboutTheDomTower()).Turn("What's that?");

        Assert.True(settings.Current.CanBeSassy());
        var sent = claude.Sent[0];
        Assert.Equal(("adaptive", "medium"), ((string?)sent["thinking"]!["type"], (string?)sent["output_config"]!["effort"]));
        Assert.True((int)sent["max_tokens"]! > settings.Current.LongestAnswerTokens);
        Assert.Contains("Sharp.", (string)sent["system"]![0]!["text"]!);
        var prompt = (string)sent["messages"]!.FromEnd(1)["content"]!;
        Assert.Contains(SassyPrompts.OnlyFromTheTexts + "[I say]\nWhat's that?\n", prompt);
        Assert.EndsWith(SassyPrompts.AfterQuestion(""), prompt);
        Assert.DoesNotContain("(Answer what I asked.", prompt);
    }

    [Theory]
    [InlineData("openai")]
    [InlineData("gemini")]
    public void Only_claude_can_be_sassy_so_the_others_are_asked_as_always(string mode)
    {
        settings.Current = settings.Current with { GuideMode = mode, Sassy = true };
        var ai = new RecordingChat();
        var chat = ConversationWith(new Dictionary<GuideAi, IChatModel> { [settings.Current.Ai()!] = ai });

        chat.Turn("What's that?");

        Assert.False(settings.Current.CanBeSassy());
        var request = Assert.Single(ai.Asked);
        Assert.False(request.MayThinkFirst);
        Assert.DoesNotContain("Sharp.", request.Instructions);
        Assert.Contains("(Answer what I asked.", ((PilotMessage)request.Messages[^1]).Text);
    }

    private sealed class RecordingChat : IChatModel
    {
        public List<ChatRequest> Asked { get; } = [];

        public ChatReply Ask(string apiKey, ChatRequest request, Action<string> onText)
        {
            Asked.Add(request);
            onText("A tower.");
            return new ChatReply([], "completed", 0, new object());
        }
    }

    [Fact]
    public void The_sassy_guide_speaks_up_in_its_own_way()
    {
        settings.Current = settings.Current with { Sassy = true };
        var claude = new FakeClaude(Streams.Text("A tower, sadly."));

        ConversationWith(claude, facts: FactsAboutTheDomTower()).PointOut(FakeTourGuide.StoryAbout("Dom Tower"));

        Assert.EndsWith(SassyPrompts.Sight + SassyPrompts.LastNamesReminder, (string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!);
    }

    [Theory]
    [InlineData("What's that on my left?", "\n\n[That side]\nleft: [{\"name\":\"Old Mill\",\"dist_nm\":1,\"clock\":9,\"side\":\"left\"}]\n\n[I say]\n")]
    [InlineData("What's behind us?", "\n\n[That side]\nbehind: no place in [What you see]. Use look with that clock position.")]
    public void A_question_about_one_side_comes_with_the_places_there(string question, string expected)
    {
        guide.Current = guide.Current with { Around = [new ListedPlace { Name = "Old Mill", DistNm = 1, Clock = 9, Side = "left" }] };
        var claude = new FakeClaude(Streams.Text("A mill."));

        ConversationWith(claude).Turn(question);

        Assert.Contains(expected, (string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!);
    }

    [Fact]
    public void Other_questions_have_no_places_of_one_side()
    {
        var claude = new FakeClaude(Streams.Text("Sure."));

        ConversationWith(claude).Turn("Is that right?");

        Assert.DoesNotContain("[That side]", (string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!);
    }

    [Theory]
    [InlineData("serper", true)]
    [InlineData("", false)]
    public void Only_with_a_serper_key_a_question_asks_to_search_before_guessing(string key, bool expected)
    {
        secrets.Keys["SERPER_API_KEY"] = key;
        var claude = new FakeClaude(Streams.Text("Sure."));

        ConversationWith(claude).Turn("Do a lot of people live here?");

        Assert.Equal(expected, ((string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!).Contains(SourceNames.For(Prompts.SearchBeforeGuessing, isSassy: false)));
    }

    [Fact]
    public void Tell_me_more_does_not_ask_to_search()
    {
        secrets.Keys["SERPER_API_KEY"] = "serper";
        var claude = new FakeClaude(Streams.Text("A tower."), Streams.Text("Old."));
        var chat = ConversationWith(claude, facts: FactsAboutTheDomTower());

        chat.Turn("What's that?");
        chat.Turn("Tell me more");

        Assert.DoesNotContain(SourceNames.For(Prompts.SearchBeforeGuessing, isSassy: false), (string)claude.Sent[1]["messages"]!.FromEnd(1)["content"]!);
    }

    [Fact]
    public void The_log_has_the_headings_as_sent_and_the_tools_offered()
    {
        ConversationWith(new FakeClaude(Streams.Text("A tower.")), facts: FactsAboutTheDomTower()).Turn("What's that?");

        Assert.Contains(logLines.Details, line => line.Contains("tools offered: look, find, whats_next, flight_recap, plan_tour, accept_plan"));
        Assert.Contains(logLines.Conversation, line => line.Contains("Wikipedia texts for this question: Dom Tower"));
    }

    [Fact]
    public void Speaking_up_gets_the_text_of_its_place()
    {
        var claude = new FakeClaude(Streams.Text("The Dom Tower."));

        ConversationWith(claude, facts: FactsAboutTheDomTower()).PointOut(FakeTourGuide.StoryAbout("Dom Tower"));

        Assert.Contains("[What you know]\nDom Tower: About Dom Tower.\n\n[Point out]\n", (string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!);
    }

    [Fact]
    public void Two_sights_are_asked_for_by_name()
    {
        var claude = new FakeClaude(Streams.Text("Hagia Sophia is a mosque. Blue Mosque has six minarets."));
        var hagiaSophia = FakeTourGuide.StoryAbout("Hagia Sophia");
        var blueMosque = FakeTourGuide.StoryAbout("Blue Mosque");

        ConversationWith(claude).PointOut(hagiaSophia with { Places = [.. hagiaSophia.Places, .. blueMosque.Places] });

        Assert.Contains("the first begins with \"Hagia Sophia\" and is only about that place, the second begins with \"Blue Mosque\"", (string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!);
    }

    [Fact]
    public void A_region_story_gets_the_text_of_the_region_and_more_of_it_afterwards()
    {
        var claude = new FakeClaude(Streams.Text("This is Utah."), Streams.Text("More."));
        var facts = FactsAboutTheDomTower();
        var chat = ConversationWith(claude, facts: facts);

        Assert.True(chat.IsReadyFor(StoryAboutUtah));
        chat.PointOut(StoryAboutUtah);
        chat.Turn("Tell me more");

        Assert.Contains("[What you know]\nUtah: About Utah.", (string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!);
        Assert.Contains("So I know which region this is about", (string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!);
        Assert.Contains("[What you know]\nUtah: About Utah.", (string)claude.Sent[1]["messages"]!.FromEnd(1)["content"]!);
    }

    [Theory]
    [InlineData("Two sentences, three at most")]
    [InlineData("Size, area, population and rank only if there is nothing better")]
    [InlineData("Every sentence retells what [What you know] says")]
    public void Only_a_region_story_is_asked_to_be_short_and_to_add_nothing(string rule)
    {
        var claude = new FakeClaude(Streams.Text("This is Utah."), Streams.Text("The Dom Tower."));
        var facts = FactsAboutTheDomTower();
        var chat = ConversationWith(claude, facts: facts);
        Assert.True(chat.IsReadyFor(StoryAboutUtah));

        chat.PointOut(StoryAboutUtah);
        chat.PointOut(FakeTourGuide.StoryAbout("Dom Tower"));

        Assert.Contains(rule, (string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!);
        Assert.DoesNotContain(rule, (string)claude.Sent[1]["messages"]!.FromEnd(1)["content"]!);
    }

    [Fact]
    public void Speaking_up_comes_without_the_places_nearby()
    {
        guide.Current = guide.Current with { Region = "Utah (state)", Recommendations = [new ListedPlace { Name = "Old Mill", DistNm = 30 }] };
        var claude = new FakeClaude(Streams.Text("This is Utah."), Streams.Text("The Dom Tower."), Streams.Text("Sure."));
        var facts = FactsAboutTheDomTower();
        var chat = ConversationWith(claude, facts: facts);
        Assert.True(chat.IsReadyFor(StoryAboutUtah));

        chat.PointOut(StoryAboutUtah);
        chat.PointOut(FakeTourGuide.StoryAbout("Dom Tower"));
        chat.Turn("Is that right?");

        string[] asked = [.. claude.Sent.Select(sent => (string)sent["messages"]!.FromEnd(1)["content"]!)];
        Assert.DoesNotContain("Old Mill", asked[0]);
        Assert.Contains("Utah (state)", asked[0]);
        Assert.DoesNotContain("Old Mill", asked[1]);
        Assert.Contains("Old Mill", asked[2]);
    }

    [Fact]
    public void FlightGuide_says_the_opening_itself_and_it_belongs_to_the_answer()
    {
        var claude = new FakeClaude(Streams.Text("People came first. Then the trains."));
        var chat = ConversationWith(claude, facts: FactsAboutTheDomTower());
        Assert.True(chat.IsReadyFor(StoryAboutUtah));

        Assert.Equal("Something about Utah. People came first. Then the trains.", chat.PointOut(StoryAboutUtah));
        Assert.Equal("Something about Utah.", voice.Said[0]);
        Assert.Equal("Something about Utah. People came first. Then the trains.", chat.Turn("Say that again"));
    }

    [Fact]
    public void No_opening_when_the_ai_has_nothing_to_tell()
    {
        var chat = ConversationWith(new FakeClaude(Streams.Text("SKIP")), facts: FactsAboutTheDomTower());
        Assert.True(chat.IsReadyFor(StoryAboutUtah));

        Assert.Equal("", chat.PointOut(StoryAboutUtah));
        Assert.Empty(voice.Said);
    }

    [Fact]
    public void Speaking_up_comes_without_tools()
    {
        var claude = new FakeClaude(Streams.Text("This is Utah."), Streams.Text("The Dom Tower."), Streams.Text("Sure."));
        var chat = ConversationWith(claude, facts: FactsAboutTheDomTower());
        Assert.True(chat.IsReadyFor(StoryAboutUtah));

        chat.PointOut(StoryAboutUtah);
        chat.PointOut(FakeTourGuide.StoryAbout("Dom Tower"));
        chat.Turn("Is that right?");

        Assert.Empty(ToolNames(claude.Sent[0]));
        Assert.Null(claude.Sent[0]["tool_choice"]);
        Assert.Empty(ToolNames(claude.Sent[1]));
        Assert.NotEmpty(ToolNames(claude.Sent[2]));
    }

    [Fact]
    public void Without_a_text_there_is_no_region_story_and_the_ai_is_not_asked()
    {
        var claude = new FakeClaude(Streams.Text("This is Utah."));
        var noWikipedia = new FakeArticleTexts { Failure = new ArticlesNotAvailableException("no internet") };
        var facts = new PlaceFacts(guide, new FakePlaceStore(), noWikipedia, settings, new ActivityLog(clock, logLines), clock);

        Assert.Equal("", ConversationWith(claude, facts: facts).PointOut(StoryAboutUtah));
        Assert.Empty(claude.Sent);
    }

    private static Story StoryAboutUtah { get; } =
        new([new ListedPlace { Name = "Utah", Wikidata = "Q829" }], IsFiller: true, new RegionChapter(new ArticleTitle("en", "Utah"), "past", "About Utah."), "Something about Utah.");

    [Fact]
    public void Loose_pronunciation_that_comes_in_bits_never_reaches_the_voice_the_log_or_the_history()
    {
        var claude = new FakeClaude(Streams.Text("That's Blois [bl|wa]. Next is Anj|ou [ɑ̃|ʒu], and [Fectio](/fˈɛk|tjoː)."));
        var chat = ConversationWith(claude);

        var answer = chat.Turn("What's that?");

        Assert.Equal("That's Blois. Next is Anjou, and Fectio.", answer);
        Assert.Equal(["That's Blois.", "Next is Anjou, and Fectio."], voice.Said);
        Assert.Equal(answer, chat.History[^1].Text);
        Assert.DoesNotContain(logLines.Lines.Concat(logLines.Details).Concat(logLines.Conversation), line => line.Contains("blwa") || line.Contains("ʒu") || line.Contains("fˈɛk"));
    }

    [Fact]
    public void Without_texts_there_is_no_facts_heading()
    {
        var claude = new FakeClaude(Streams.Text("A tower."));

        ConversationWith(claude).Turn("What's that?");

        Assert.DoesNotContain("[What you know]", (string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!);
    }

    [Fact]
    public void Answers_are_spoken_sentence_by_sentence()
    {
        var claude = new FakeClaude(Streams.Text("That's the Dom tower. It's the tal|lest in the country! Lo|vely, isn't it"));

        var answer = ConversationWith(claude).Turn("What's that tower?");

        Assert.Equal(["That's the Dom tower.", "It's the tallest in the country!", "Lovely, isn't it"], voice.Said);
        Assert.Equal("That's the Dom tower. It's the tallest in the country! Lovely, isn't it", answer);
        var request = claude.Sent[0];
        Assert.Equal("claude-haiku-5-5", (string?)request["model"]);
        var question = (string)request["messages"]!.FromEnd(1)["content"]!;
        Assert.Contains("[What you see]", question);
        Assert.Contains("Dom Tower", question);
        Assert.Contains("[I say]\nWhat's that tower?", question);
        Assert.Equal("ephemeral", (string?)request["system"]![0]!["cache_control"]!["type"]);
        Assert.Equal("disabled", (string?)request["thinking"]!["type"]);                 // no pause, no tokens spent thinking
        Assert.Equal(["look", "find", "whats_next", "flight_recap", "plan_tour", "accept_plan"], ToolNames(request));                              // no Serper key: no web search
        Assert.Equal("sk-test", claude.ApiKey);
    }

    [Theory]
    [InlineData("Say that again")]
    [InlineData("Sorry, can you repeat that?")]
    [InlineData("what?")]
    [InlineData("Could you say it again please, guide?")]
    [InlineData("What did you just say?")]
    public void A_repeat_request_replays_the_last_answer_without_asking_claude(string request)
    {
        var claude = new FakeClaude(Streams.Text("That's the Dom tower. It's the tallest in the country."));
        var chat = ConversationWith(claude);
        chat.Turn("What's that tower?");

        var answer = chat.Turn(request);

        Assert.Single(claude.Sent);
        Assert.Equal("That's the Dom tower. It's the tallest in the country.", answer);
        Assert.Equal(["That's the Dom tower.", "It's the tallest in the country.", "That's the Dom tower.", "It's the tallest in the country."], voice.Said);
    }

    [Theory]
    [InlineData("What's that?")]
    [InlineData("Tell me again about the castle")]
    [InlineData("What was that castle called?")]
    public void A_question_that_only_sounds_like_a_repeat_goes_to_claude(string question)
    {
        var claude = new FakeClaude(Streams.Text("That's the Dom tower."), Streams.Text("Muiderslot."));
        var chat = ConversationWith(claude);
        chat.Turn("What's that tower?");

        chat.Turn(question);

        Assert.Equal(2, claude.Sent.Count);
    }

    [Fact]
    public void A_repeat_request_before_any_answer_goes_to_claude()
    {
        var claude = new FakeClaude(Streams.Text("Hello."));

        ConversationWith(claude).Turn("Say that again");

        Assert.Single(claude.Sent);
    }

    [Fact]
    public void The_guide_gets_the_instructions_for_api_mode()
    {
        var claude = new FakeClaude(Streams.Text("Hello."));

        ConversationWith(claude).Turn("Hi");

        var system = (string)claude.Sent[0]["system"]![0]!["text"]!;
        Assert.Contains("[What you see] comes with each message.", system);
        Assert.DoesNotContain("Call the guide_book tool.", system);
    }

    [Fact]
    public void Tools_are_used_and_then_forgotten()
    {
        var claude = new FakeClaude(Streams.ToolCall("look", new { clock = 2, distance_nm = 1 }), Streams.Text("That road is the A12."));
        var chat = ConversationWith(claude);

        chat.Turn("What's that road at my two o'clock?");

        var look = Assert.Single(placeTools.Looks);
        Assert.Equal((2, 1.0), (look.Clock, look.DistanceNm));
        Assert.Equal(guide.Current, look.GuideBook);                                          // the guide book from memory
        var result = claude.Sent[1]["messages"]!.FromEnd(1)["content"]![0]!;
        Assert.Equal("tool_result", (string?)result["type"]);
        Assert.Contains("A12", (string)result["content"]!);
        Assert.Equal(
            [("user", "What's that road at my two o'clock?"), ("assistant", "That road is the A12.")],
            chat.History);
    }

    [Fact]
    public void Half_a_sentence_before_a_tool_is_not_said()
    {
        // What happened over Nieuwegein: the guide stopped halfway to look, then thought it had answered.
        var claude = new FakeClaude(
            Streams.TextThenToolCall("All good up here. With Nieuwegein just off your", "look", new { }),
            Streams.Text("Nieuwegein is just off your right wing."));

        var answer = ConversationWith(claude).Turn("What's up?");

        Assert.Equal(["All good up here.", "Nieuwegein is just off your right wing."], voice.Said);
        Assert.Equal("All good up here. Nieuwegein is just off your right wing.", answer);
        var claudeSaid = claude.Sent[1]["messages"]!.FromEnd(2)["content"]!;
        Assert.Equal("text", (string?)claudeSaid[0]!["type"]);
        Assert.Equal("All good up here.", (string?)claudeSaid[0]!["text"]);                 // without the half sentence
        Assert.Equal("tool_use", (string?)claudeSaid[1]!["type"]);
    }

    [Fact]
    public void Thinking_is_sent_back_unchanged_after_a_tool()
    {
        var claude = new FakeClaude(Streams.ThinkingThenToolCall("look", new { }), Streams.Text("A field."));

        ConversationWith(claude).Turn("What's below?");

        var claudeSaid = claude.Sent[1]["messages"]!.FromEnd(2)["content"]!;
        Assert.Equal("thinking", (string?)claudeSaid[0]!["type"]);
        Assert.Equal("", (string?)claudeSaid[0]!["thinking"]);
        Assert.Equal("abc", (string?)claudeSaid[0]!["signature"]);
        Assert.Equal("tool_use", (string?)claudeSaid[1]!["type"]);
    }

    [Fact]
    public void After_three_tool_rounds_the_guide_has_to_answer()
    {
        var round = () => Streams.ToolCall("find", new { name = "x" });
        var claude = new FakeClaude(round(), round(), round(), Streams.Text("Sorry, no idea."));

        var answer = ConversationWith(claude).Turn("Where's X?");

        Assert.Equal("Sorry, no idea.", answer);
        Assert.Equal([null, null, null, "none"], claude.Sent.Select(request => (string?)request["tool_choice"]?["type"]));
    }

    [Theory]
    [InlineData("claude-haiku-5-5", "disabled")]
    [InlineData("claude-sonnet-5-5", "between_tools")]
    [InlineData("claude-of-long-ago", null)]
    public void Claude_is_asked_once_how_a_model_can_leave_out_its_thinking(string model, string? thinking)
    {
        settings.Current = settings.Current with { ClaudeModel = model };
        var claude = new FakeClaude(Streams.Text("Hello."), Streams.Text("Hello again."));
        var chat = ConversationWith(claude);

        chat.Turn("Hi");
        chat.Turn("Hi there");

        Assert.Equal([thinking, thinking], claude.Sent.Select(request => (string?)request["thinking"]?["type"]));
        Assert.Equal([model], claude.ModelsAsked);
    }

    [Fact]
    public void Speaking_up_can_be_skipped()
    {
        var claude = new FakeClaude(Streams.Text("SKIP"));
        var chat = ConversationWith(claude);

        var answer = chat.PointOut(new Story([new ListedPlace { Name = "Dom Tower", Fame = "famous", DistNm = 1.2, Clock = 2, Wikidata = "Q1" }], IsFiller: false));

        Assert.Equal("", answer);
        Assert.Empty(voice.Said);
        Assert.Empty(chat.History);
        Assert.Contains(
            "[Point out]\n[{\"name\":\"Dom Tower\",\"fame\":\"famous\"}]\n",
            (string)claude.Sent[0]["messages"]!.FromEnd(1)["content"]!);
    }

    [Fact]
    public void A_sentence_that_only_starts_with_the_letters_of_skip_is_said()
    {
        var chat = ConversationWith(new FakeClaude(Streams.Text("Skipton Castle is old.")));

        chat.PointOut(new Story([new ListedPlace { Name = "Skipton Castle" }], IsFiller: false));

        Assert.Equal(["On your left: Skipton Castle.", "Skipton Castle is old."], voice.Said);
    }

    [Fact]
    public void Only_recent_exchanges_are_sent()
    {
        var claude = new FakeClaude(Enumerable.Range(0, 15).Select(index => (IEnumerable<string>)Streams.Text($"Answer {index}.")).ToArray());
        var chat = ConversationWith(claude);

        for (var index = 0; index < 15; index++)
        {
            chat.Turn($"Question {index}");
        }

        Assert.Equal(settings.Current.RememberedExchanges * 2, chat.History.Count);
        Assert.Equal("Question 5", chat.History[0].Text);
    }

    [Fact]
    public void Pressing_the_key_stops_the_rest_of_the_answer()
    {
        var chat = default(ChatTurn);
        IEnumerable<string> Answer()
        {
            foreach (var line in Streams.Text("First sentence. |Second sentence. Third sentence."))
            {
                if (line.Contains("Second"))
                {
                    chat!.Interrupt();                                                    // the pilot presses the key here
                }

                yield return line;
            }
        }

        chat = ConversationWith(new FakeClaude(Answer()));
        chat.Turn("Hi");

        Assert.Equal(["First sentence."], voice.Said);
    }

    [Fact]
    public void After_the_key_is_pressed_the_AI_is_not_asked_to_go_on()
    {
        var chat = default(ChatTurn);
        IEnumerable<string> Answer()
        {
            chat!.Interrupt();                                                            // the pilot presses the key here
            foreach (var line in Streams.ToolCall("look", new { clock = 2, distance_nm = 1 }))
            {
                yield return line;
            }
        }

        var claude = new FakeClaude(Answer(), Streams.Text("That road is the A12."));
        chat = ConversationWith(claude);
        chat.Turn("What's that road?");

        Assert.Single(claude.Sent);
    }

    [Fact]
    public void Web_search_is_kept_short()
    {
        var reply = """
            {"answerBox":{"answer":"Open until 17:00","link":"x"},
             "knowledgeGraph":{"title":"De Haar","type":"Castle","imageUrl":"x"},
             "organic":[{"title":"R0","snippet":"S0","link":"x"},{"title":"R1","snippet":"S1"},{"title":"R2","snippet":"S2"},{"title":"R3","snippet":"S3"},{"title":"R4","snippet":"S4"}]}
            """;

        var short_ = WebSearchAnswer.Shorten(reply).ToJsonString();

        Assert.Equal(
            """{"answer":{"answer":"Open until 17:00"},"about":{"title":"De Haar","type":"Castle"},"results":[{"title":"R0","snippet":"S0"},{"title":"R1","snippet":"S1"},{"title":"R2","snippet":"S2"}]}""",
            short_);
    }

    [Fact]
    public void With_a_serper_key_Claude_may_search_the_web()
    {
        secrets.Keys["SERPER_API_KEY"] = "serper";
        var search = new FakeSearch("""{"organic":[{"title":"Opening hours","snippet":"9 to 5"}]}""");
        var claude = new FakeClaude(Streams.ToolCall("web_search", new { query = "Kasteel de Haar opening hours" }), Streams.Text("It opens at nine."));

        ConversationWith(claude, search).Turn("Is the castle open?");

        Assert.Equal(["look", "find", "whats_next", "flight_recap", "plan_tour", "accept_plan", "web_search"], ToolNames(claude.Sent[0]));
        Assert.Equal([("serper", "Kasteel de Haar opening hours")], search.Asked);
        Assert.Contains("9 to 5", (string)claude.Sent[1]["messages"]!.FromEnd(1)["content"]![0]!["content"]!);
    }

    [Fact]
    public void A_tool_that_fails_tells_Claude_in_words()
    {
        var toolbox = new ApiTools(new FailingPlaceTools(), new FakeSearch(""), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));

        var result = toolbox.Run("look", new JsonObject(), guide.Current);

        Assert.Equal("InvalidOperationException: FlightGuide doesn't know where we are: sim not running", result);
    }

    [Fact]
    public void An_answer_that_got_too_long_in_the_middle_of_a_tool_call_keeps_what_was_said()
    {
        var tooLong = Streams.Events(
            new { type = "content_block_start", index = 1, content_block = new { type = "tool_use", id = "t1", name = "look", input = new { } } },
            new { type = "content_block_delta", index = 1, delta = new { type = "input_json_delta", partial_json = "{\"clo" } },
            new { type = "content_block_stop", index = 1 },
            new { type = "message_delta", delta = new { stop_reason = "max_tokens" }, usage = new { output_tokens = 2000 } });
        var claude = new FakeClaude([.. Streams.Text("That's the Lek.")[..^1], .. tooLong]);
        var conversation = ConversationWith(claude);

        var answer = conversation.Turn("What's that river?");

        Assert.Equal("That's the Lek.", answer);
        Assert.Equal(("assistant", "That's the Lek."), conversation.History[^1]);
        Assert.Empty(placeTools.Looks);
    }

    [Fact]
    public void The_stream_of_an_error_event_becomes_a_problem()
    {
        var claude = new FakeClaude(Streams.Events(new { type = "error", error = new { message = "Overloaded" } }));

        var problem = Assert.Throws<InvalidOperationException>(() => ConversationWith(claude).Turn("Hi"));

        Assert.Equal("Overloaded", problem.Message);
    }

    [Fact]
    public void Sentences_end_at_a_stop_followed_by_a_space()
    {
        Assert.Equal(["One.", "Two!", "Three?", "Four"], SentenceSplitter.Split("One. Two! Three? Four"));
    }

    private static string[] ToolNames(JsonObject request) => [.. request["tools"]!.AsArray().Select(tool => (string)tool!["name"]!)];

    private sealed class FakeSearch(string answer) : IWebSearchTransport
    {
        public List<(string Key, string Query)> Asked { get; } = [];

        public string Search(string apiKey, string query)
        {
            Asked.Add((apiKey, query));
            return answer;
        }
    }

    private sealed class FailingPlaceTools : ILookAndFind
    {
        public PlaceAnswer Look(GuideBook guideBook, int? clock, double? distanceNm) =>
            throw new InvalidOperationException("FlightGuide doesn't know where we are: sim not running");

        public PlaceAnswer Find(GuideBook guideBook, string name) => throw new NotSupportedException();
    }
}

internal static class JsonArrayEnd
{
    /// <summary>The n-th item from the end of a JSON array (1 = the last).</summary>
    public static JsonNode FromEnd(this JsonNode array, int n) => array.AsArray()[array.AsArray().Count - n]!;
}
