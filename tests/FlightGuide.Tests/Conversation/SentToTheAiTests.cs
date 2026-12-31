using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Conversation;

/// <summary>
/// Exactly what goes to the AI for the pilot's questions and for speaking up, against golden\sent-to-the-ai.json: recorded before the
/// button on a selected place was made, so that button cannot change them.
/// </summary>
public class SentToTheAiTests
{
    private const string OnlyTheOldMill = "[What you know]\nOld Mill: About Old Mill.\nHistory: Long ago in Old Mill.\n\n(Go on about what you just told me. Don't switch to another place. Everything you tell about a place must be in [What you know]: pick what you haven't told me yet. Nothing from memory, also when you're sure of it: no extra dates, names, numbers, causes or details. When that runs out, just stop, without saying so. Only if there was nothing new at all, say in a few words that that's all there is to this place. Never mention facts or [What you see], or how much you know.)\n\n[I say]\n";
    private const string AboutTheOldMill = "(You just told me about Old Mill, the place I selected on my screen.";

    private readonly FakeSettings settings = new() { Current = new GuideSettings { GuideMode = "api" } };
    private readonly FakeSecretStore secrets = new();
    private readonly FakeTourGuide guide = new();
    private readonly FakeClock clock = new();

    public SentToTheAiTests() => secrets.Keys["CLAUDE_API_KEY"] = "sk-test";

    [Fact]
    public void Questions_and_speaking_up_are_sent_as_recorded()
    {
        var claude = new FakeClaude(
            Streams.Text("The Dom Tower."), Streams.ToolCall("look", new { clock = 9 }), Streams.Text("An old mill."), Streams.Text("Look, the Dom Tower."));
        var conversation = ConversationWith(claude);

        conversation.Turn("What's that?");
        conversation.Turn("And what's that on my left?");
        conversation.PointOut(FakeTourGuide.StoryAbout("Dom Tower"));

        var sent = new JsonArray([.. claude.Sent.Select(request => request.DeepClone())]);
        var recorded = JsonNode.Parse(File.ReadAllText(TestFiles.Golden("sent-to-the-ai.json")));
        Assert.True(JsonNode.DeepEquals(recorded, sent), sent.ToJsonString());
    }

    [Fact]
    public void A_selected_place_is_sent_alone_and_remembered()
    {
        var claude = new FakeClaude(Streams.Text("A castle."), Streams.Text("Old Mill it is."), Streams.Text("More."), Streams.Text("A town."));
        var conversation = ConversationWith(claude);
        conversation.Turn("What's that?");

        var answer = conversation.TellAbout(new ListedPlace { Name = "Old Mill", Wikipedia = true, DistNm = 1, Clock = 9, Side = "left" });
        conversation.Turn("How old is it?");
        conversation.Turn("And what else is there?");

        Assert.Equal("Old Mill it is.", answer);
        var asked = (string)Assert.Single(claude.Sent[1]["messages"]!.AsArray())!["content"]!;
        Assert.DoesNotContain("Dom Tower", asked);
        Assert.Contains("[Selected place]\n{\"name\":\"Old Mill\",\"wikipedia\":true,\"dist_nm\":1,\"clock\":9,\"side\":\"left\"}", asked);
        Assert.EndsWith("[I say]\nTell me about this place only, in two sentences.", asked);
        Assert.Contains("[What you know]\nOld Mill: About Old Mill.", asked);
        Assert.Equal("none", (string?)claude.Sent[1]["tool_choice"]!["type"]);
        Assert.Equal((string)claude.Sent[0]["system"]![0]!["text"]!, (string)claude.Sent[1]["system"]![0]!["text"]!);
        Assert.Equal("Tell me about Old Mill.", (string)claude.Sent[2]["messages"]![2]!["content"]!);
        Assert.Equal("Old Mill it is.", (string)claude.Sent[2]["messages"]![3]!["content"]!);
        Assert.Contains(AboutTheOldMill, LastMessage(claude.Sent[2]));
        Assert.Contains("[What you know]\nOld Mill: ", LastMessage(claude.Sent[2]));
        Assert.DoesNotContain(AboutTheOldMill, LastMessage(claude.Sent[3]));                  // only the first question after the button
    }

    [Fact]
    public void More_about_a_selected_place_gets_only_its_text_every_time()
    {
        var claude = new FakeClaude(Streams.Text("The mill stands near the Dom Tower."), Streams.Text("The Dom Tower sees it."), Streams.Text("More."));
        var conversation = ConversationWith(claude);

        conversation.TellAbout(new ListedPlace { Name = "Old Mill", Wikipedia = true, DistNm = 1, Clock = 9, Side = "left" });
        conversation.Turn("Tell me more");
        conversation.Turn("tell me more!");

        Assert.Contains(OnlyTheOldMill, LastMessage(claude.Sent[1]));
        Assert.Contains(OnlyTheOldMill, LastMessage(claude.Sent[2]));
    }

    [Fact]
    public void More_after_speaking_up_gets_that_story_unless_the_guide_stayed_silent()
    {
        var claude = new FakeClaude(Streams.Text("The mill."), Streams.Text(""), Streams.Text("More."), Streams.Text("The tower, near the Old Mill."), Streams.Text("More."));
        var conversation = ConversationWith(claude);

        conversation.TellAbout(new ListedPlace { Name = "Old Mill", Wikipedia = true, DistNm = 1, Clock = 9, Side = "left" });
        conversation.PointOut(FakeTourGuide.StoryAbout("Dom Tower"));
        conversation.Turn("Tell me more");
        conversation.PointOut(FakeTourGuide.StoryAbout("Dom Tower"));
        conversation.Turn("Tell me more");

        Assert.Contains(OnlyTheOldMill, LastMessage(claude.Sent[2]));
        Assert.Contains("[What you know]\nDom Tower: ", LastMessage(claude.Sent[4]));
        Assert.DoesNotContain("Old Mill: ", LastMessage(claude.Sent[4]));
    }

    [Fact]
    public void More_after_a_question_gets_the_same_texts_and_the_places_the_guide_named()
    {
        var claude = new FakeClaude(Streams.Text("A tower."), Streams.Text("It looks out over the Old Mill."), Streams.Text("More."), Streams.Text("Jokes."));
        var conversation = ConversationWith(claude);

        conversation.Turn("What's that?");
        conversation.Turn("Tell me more");
        conversation.Turn("Tell me more");
        conversation.Turn("Tell me more jokes");

        Assert.Contains("[What you know]\nDom Tower: About Dom Tower.\n\n(If you tell something about a place, all of it must be in [What you know]", LastMessage(claude.Sent[0]));
        Assert.Contains("[What you know]\nDom Tower: About Dom Tower.\n\n(Go on about", LastMessage(claude.Sent[1]));
        Assert.Contains("(Go on about", LastMessage(claude.Sent[2]));
        Assert.DoesNotContain("(Go on about", LastMessage(claude.Sent[3]));
        Assert.Contains("\"around\"", LastMessage(claude.Sent[3]));
        Assert.Equal(7, claude.Sent[3]["messages"]!.AsArray().Count);                          // a new question gets the whole conversation again
    }

    [Fact]
    public void More_gets_only_the_conversation_about_the_topic_and_no_other_places()
    {
        var claude = new FakeClaude(Streams.Text("A joke."), Streams.Text("A tower."), Streams.Text("More."), Streams.Text("Even more."));
        var conversation = ConversationWith(claude);

        conversation.Turn("Tell me a joke");
        conversation.Turn("What's that?");
        conversation.Turn("Tell me more");
        conversation.Turn("Tell me more");

        Assert.Equal(["What's that?", "A tower."], claude.Sent[2]["messages"]!.AsArray().SkipLast(1).Select(message => (string)message!["content"]!));
        Assert.Equal(["What's that?", "A tower.", "Tell me more", "More."], claude.Sent[3]["messages"]!.AsArray().SkipLast(1).Select(message => (string)message!["content"]!));
        Assert.DoesNotContain("\"around\"", LastMessage(claude.Sent[2]));
    }

    [Theory]
    [InlineData("Tell me more.", true)]
    [InlineData("  tell me MORE!", true)]
    [InlineData("Go on.", true)]
    [InlineData("Tell me more jokes", false)]
    [InlineData("Tell me more about Utrecht", false)]
    [InlineData("Don't tell me more", false)]
    [InlineData("", false)]
    public void Only_the_whole_phrase_asks_for_more(string said, bool isMore) => Assert.Equal(isMore, MoreRequest.Is(said, ["go on", "Tell me more!"]));

    [Fact]
    public void Without_a_text_the_ai_is_not_asked()
    {
        var claude = new FakeClaude();

        var answer = ConversationWith(claude).TellAbout(new ListedPlace { Name = "Barn", DistNm = 1.4, Clock = 9, Side = "left" });

        Assert.Equal("Barn is on the left, about 1.4 miles away. I don't have any information about it.", answer);
        Assert.Empty(claude.Sent);
    }

    private static string LastMessage(JsonObject request) => (string)request["messages"]!.FromEnd(1)["content"]!;

    private ChatTurn ConversationWith(FakeClaude claude)
    {
        guide.Current = guide.Current with
        {
            Around =
            [
                new ListedPlace { Name = "Dom Tower", Wikipedia = true, DistNm = 1, Clock = 12, Side = "ahead" },
                new ListedPlace { Name = "Old Mill", DistNm = 1, Clock = 9, Side = "left" },
            ],
        };
        var places = new FakePlaceStore();
        places.Add(new Place(
            "wiki:1", "Dom Tower", "Wikipedia landmark", PlaceSource.Wikipedia, null, [new LatLon(52.09, 5.12)], HasWikipediaArticle: true, Language: "en"));
        places.Add(new Place(
            "wiki:2", "Old Mill", "Wikipedia landmark", PlaceSource.Wikipedia, null, [new LatLon(52.09, 5.10)], HasWikipediaArticle: true, Language: "en"));
        var log = new ActivityLog(clock, new ListLogWriter());
        var facts = new PlaceFacts(guide, places, new FakeArticleTexts(), settings, log, clock);
        facts.Step();
        var toolbox = new ApiTools(new FakeLookAndFind(), new NoSearch(), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        return new ChatTurn(claude.AsChatModels(), secrets, toolbox, guide, new FakeVoice(), settings, new FakeInstructions(), log, clock, facts: facts);
    }
}
