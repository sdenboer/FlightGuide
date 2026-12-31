using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>The recent conversation, and one turn at a time with the AI you chose (tools included). Each finished sentence goes to the voice straight away.</summary>
public sealed partial class ChatTurn(
    IReadOnlyDictionary<GuideAi, IChatModel> chatModels,
    ISecretStore secrets,
    ApiTools toolbox,
    ITourGuide guide,
    ITextToSpeech voice,
    ISettingsStore settings,
    IInstructions instructionFiles,
    ActivityLog log,
    IClock clock,
    IPronouncer? pronouncer = null,
    PlaceFacts? facts = null)
{
    private const int MaxToolRounds = 3;
    private const int MessagesInOneExchange = 2;
    private static readonly TimeSpan BeforeAskingAgain = TimeSpan.FromSeconds(1);

    /// <summary>A tool's answer in the log is cut off after this many characters.</summary>
    private const int LongestToolResultInLog = 2000;

    private readonly List<(string Role, string Text)> history = [];       // plain text only: guide book and tool results are not kept
    private readonly Lock cuttingOff = new();
    private int interruptions;                                            // how often the pilot pressed the key, or the button on a place
    private int answeringSince;                                           // the latest of those when the question was asked
    private ListedPlace? justSelected;                                    // the last answer was about this place: the next question may be too
    private Topic topic = new([], Messages: 0, IsCertain: false);

    /// <summary>When the first bit of the latest answer came in.</summary>
    public DateTimeOffset? FirstTextAt { get; private set; }

    public IReadOnlyList<(string Role, string Text)> History => history;

    public int Interruptions => Volatile.Read(ref interruptions);

    /// <summary>The pilot pressed a button: the voice stops and says no more of this answer. Returns the number of this interruption.</summary>
    public int Interrupt()
    {
        lock (cuttingOff)
        {
            var interruption = Interlocked.Increment(ref interruptions);
            voice.Stop();
            return interruption;
        }
    }

    /// <summary>
    /// Says this instead of what the voice is saying now, unless the pilot is talking. Returns the number of this interruption, or null.
    /// A key that is pressed at the same moment either comes first and is seen here, or comes after this and stops the voice.
    /// </summary>
    public int? SayInstead(IReadOnlyList<string> sentences, Func<bool> isPilotTalking)
    {
        lock (cuttingOff)
        {
            if (isPilotTalking())
            {
                return null;
            }

            var interruption = Interrupt();
            foreach (var sentence in sentences)
            {
                voice.Say(sentence);
            }

            return interruption;
        }
    }

    /// <summary>The next answer is to what was asked at this interruption. A later one cuts it off, also when it came before the AI was asked.</summary>
    public void AnswerSince(int interruption) => answeringSince = interruption;

    /// <summary>Was the latest answer cut off by the pilot?</summary>
    public bool WasInterrupted => Interruptions != answeringSince;

    /// <summary>Did you pass the place while the AI was thinking about it? Then the guide said nothing.</summary>
    public bool WasTooLate { get; private set; }

    /// <summary>False while the Wikipedia text for this story is still on its way.</summary>
    public bool IsReadyFor(Story story) => facts?.IsReadyFor(story) ?? true;

    /// <summary>The guide speaks up about the place FlightGuide picked. Empty when the guide knows nothing true to say about it.</summary>
    public string PointOut(Story story) => settings.Current.UseAi ? Turn("", story) : ReadAbout(story);

    /// <summary>The guide's answer to what was said (or, when speaking up, to nothing). Empty when the guide has nothing to say.</summary>
    public string Turn(string said, Story? story = null)
    {
        var speakingUp = story is not null;
        if (!speakingUp && LastAnswer() is { } last)
        {
            if (RepeatRequest().IsMatch(said))
            {
                return Repeat(last);
            }

            if (MoreRequest.Is(said, settings.Current.FollowUpPhrases))
            {
                return TellMore(said, last);
            }
        }

        var isAboutTheRegion = story?.Chapter is not null;
        var storyTexts = story is null ? "" : facts?.ForStory(story) ?? "";
        if (isAboutTheRegion && storyTexts.Length == 0)
        {
            return "";                                               // without the article the AI would tell from memory
        }

        var guideBook = speakingUp ? guide.CurrentGuideBook().WithoutPlaces() : guide.CurrentGuideBook();         // else it tells about a place nearby
        var guideBookJson = JsonOf(guideBook);
        var speech = StartAnswer(mayStaySilent: speakingUp, story is null ? null : () => OpeningOf(story), story?.Places);
        var prompt = story is null
            ? QuestionPrompt(guideBook, guideBookJson, said)
            : Prompts.ForSpeakingUp(guideBookJson, storyTexts, story, settings.Current.IsSassy());
        justSelected = null;
        Ask([.. history.Select(Message), new PilotMessage(prompt)], guideBook, speech, speakingUp ? [] : toolbox.Definitions(), MaxToolRounds, mayStaySilent: speakingUp);
        WasTooLate = speech.IsTooLate;
        if (speech.Text.Length > 0)
        {
            if (!speakingUp)
            {
                guide.MarkNamed(guideBook, NameMarkup.Plain(speech.Text));
            }

            Remember(speakingUp ? "(You spoke up)" : said, speech.Text);
            StartTopic(isCertain: speakingUp);
        }

        return speech.Text;
    }

    /// <summary>
    /// The guide goes on about the topic. The AI gets no other places and no older conversation, so it has nothing to wander off to.
    /// </summary>
    private string TellMore(string said, string lastAnswer)
    {
        var guideBook = guide.CurrentGuideBook();
        var guideBookJson = JsonOf(guideBook.WithoutPlaces());
        var speech = StartAnswer(mayStaySilent: false);
        var texts = facts?.ForMore(topic, NameMarkup.Plain(lastAnswer)) ?? "";
        var prompt = Prompts.ForQuestion(guideBookJson, texts, Prompts.GoOn, said, isSassy: settings.Current.IsSassy());
        justSelected = null;
        Ask([.. history.TakeLast(topic.Messages).Select(Message), new PilotMessage(prompt)], guideBook, speech, toolbox.Definitions(), MaxToolRounds, mayStaySilent: false);
        if (speech.Text.Length > 0)
        {
            guide.MarkNamed(guideBook, NameMarkup.Plain(speech.Text));
            Remember(said, speech.Text);
            topic = topic with { Messages = topic.Messages + MessagesInOneExchange };
        }

        return speech.Text;
    }

    /// <summary>
    /// The guide tells about the place the pilot selected on the page. The AI gets only that place: no earlier conversation, no other
    /// places and no tools, so a small model has nothing to wander off to. The answer is remembered, so "tell me more" works.
    /// Without a text the AI is not asked: it would make up a story.
    /// </summary>
    public string TellAbout(ListedPlace place)
    {
        if (!settings.Current.UseAi)
        {
            return ReadAbout(place);
        }

        var speech = StartAnswer(mayStaySilent: false, toldAbout: [place]);
        var text = facts?.ForSelected(place) ?? "";
        if (text.Length == 0)
        {
            speech.Add(WhereItIs(place));
            speech.Finish();
            log.Write("Tour guide: no text about the selected place, no call");
        }
        else
        {
            var guideBook = guide.CurrentGuideBook().WithoutPlaces();
            var isSassy = settings.Current.IsSassy();
            var request = InstructionText.ForTone(instructionFiles.ForSelectedPlace(), isSassy);
            var prompt = Prompts.ForSelectedPlace(JsonOf(guideBook), text, place, request, isSassy);
            Ask([new PilotMessage(prompt)], guideBook, speech, toolbox.Definitions(), maxToolRounds: 0, mayStaySilent: false);
        }

        if (speech.Text.Length > 0)
        {
            Remember(QuestionAbout(place), speech.Text);
            justSelected = place;
            StartTopic(isCertain: true);
        }

        return speech.Text;
    }

    private static string WhereItIs(ListedPlace place)
    {
        if (place.Side == Sides.RightBelow)
        {
            return $"{place.Name} is right below you. I don't have any information about it.";
        }

        var where = place.Side is Sides.Left or Sides.Right ? $"on the {place.Side}" : place.Side;
        return string.Create(CultureInfo.InvariantCulture, $"{place.Name} is {where}, about {place.DistNm:0.#} miles away. I don't have any information about it.");
    }

    /// <summary>What the pilot would have said instead of pressing the button.</summary>
    public static string QuestionAbout(ListedPlace place) => $"Tell me about {place.Name}.";

    private string JsonOf(GuideBook guideBook)
    {
        var json = PageJson.Of(guideBook)!.ToJsonString(PageJson.Options);
        log.Detail($"guide book sent: {json}");
        return json;
    }

    private SpokenAnswer StartAnswer(bool mayStaySilent, Func<string?>? opening = null, IReadOnlyList<ListedPlace>? toldAbout = null)
    {
        FirstTextAt = null;
        IsFromWikipedia = false;
        // Looked up at the first sentence: by then the places of the Wikipedia texts for this answer are known.
        var localNames = pronouncer is null
            ? null
            : new Lazy<LocalNamePronunciation>(() => new LocalNamePronunciation(guide.LocalNames([.. toldAbout ?? [], .. facts?.Sent ?? []])));
        return new SpokenAnswer(voice, localNames, pronouncer, mayStaySilent, opening, () => WasInterrupted);
    }

    /// <summary>What FlightGuide says itself when it speaks up; it is in no answer of the AI, so it goes in the log here.</summary>
    private string? OpeningOf(Story story)
    {
        var opening = guide.OpeningNow(story);
        if (opening is not null)
        {
            log.Conversation($"FlightGuide's opening: {opening}");
        }

        return opening;
    }

    private string QuestionPrompt(GuideBook guideBook, string guideBookJson, string said)
    {
        var lastTold = justSelected?.Name ?? NameMarkup.Plain(LastAnswer() ?? "");
        var texts = facts?.ForQuestion(guideBook, said, lastTold) ?? "";
        var aboutSelected = justSelected is null ? "" : Prompts.JustSelected(justSelected);
        var isSassy = settings.Current.IsSassy();
        var onlyFromTheTexts = isSassy ? SassyPrompts.OnlyFromTheTexts : Prompts.OnlyFromTheTexts;
        var aboutThePlaces = aboutSelected + Prompts.PlacesOnAskedSide(guideBook, said) + (texts.Length > 0 ? onlyFromTheTexts : "");
        return Prompts.ForQuestion(guideBookJson, texts, aboutThePlaces, said, toolbox.CanSearchWeb, isSassy);
    }

    /// <param name="tools">None for a region story: with tools a small model says "let me look", and that is then the whole story.</param>
    private void Ask(
        List<ChatMessage> messages, GuideBook guideBook, SpokenAnswer speech, IReadOnlyList<ChatTool> tools, int maxToolRounds, bool mayStaySilent)
    {
        var summary = Converse(messages, guideBook, speech, tools, maxToolRounds);
        speech.Finish();
        LogAnswer(summary, speech, isEmptyOnPurpose: mayStaySilent);
    }

    /// <summary>Asks the AI, and runs the tools it calls, until it is done. What it says goes to the voice as it comes in.</summary>
    private TurnSummary Converse(
        List<ChatMessage> messages, GuideBook guideBook, SpokenAnswer speech, IReadOnlyList<ChatTool> tools, int maxToolRounds)
    {
        var now = settings.Current;
        var ai = now.Ai() ?? throw new InvalidOperationException("The guide is not in API mode.");
        var apiKey = secrets.Load(ai.KeyName);
        var nameToGreet = history.Count == 0 ? now.PilotName : "";
        var instructions = InstructionText.ForApi(instructionFiles.Template(), nameToGreet, now.IsSassy());
        var toolsOffered = tools.Select(tool => tool with { Description = SourceNames.For(tool.Description, now.IsSassy()) }).ToList();
        var toolsUsed = new List<string>();
        for (var calls = 1; ; calls++)
        {
            speech.StartRound();
            var text = new StringBuilder();
            var mayUseTools = calls <= maxToolRounds;                       // the last round: answer with what you have
            var request = new ChatRequest(now.ModelOf(ai), now.LongestAnswerTokens, instructions, messages, toolsOffered, mayUseTools, MayThinkFirst: now.IsSassy());
            var reply = AskTwiceWhenBusy(chatModels[ai], apiKey, request, calls, bit =>
            {
                FirstTextAt ??= clock.Now;
                text.Append(bit);
                speech.Add(bit);
            });
            LogWhatWasSaid(calls, reply, text.ToString());
            var isSwitchedOff = !settings.Current.UseAi;                    // in the meantime, on the page: then no AI is asked again
            if (reply.ToolCalls.Count == 0 || !mayUseTools || WasInterrupted || isSwitchedOff)
            {
                return new TurnSummary(request.Model, calls, toolsUsed, reply.Ended);
            }

            toolsUsed.AddRange(reply.ToolCalls.Select(call => call.Name));
            speech.DropUnfinishedSentence();
            messages.Add(new ToolRound(reply, speech.SaidThisRound, reply.ToolCalls.Select(call => Run(call, guideBook)).ToList()));
        }
    }

    /// <summary>Nothing has been said yet when the AI is busy, so asking again does not repeat anything.</summary>
    private ChatReply AskTwiceWhenBusy(IChatModel model, string apiKey, ChatRequest request, int round, Action<string> onText)
    {
        try
        {
            return AskAndLog(model, apiKey, request, round, onText);
        }
        catch (ChatModelException problem) when (problem.IsTemporary && !WasInterrupted)
        {
            log.Write($"Tour guide: asking once more, because of {problem.Message}");
            clock.Wait(BeforeAskingAgain);
            return AskAndLog(model, apiKey, request, round, onText);
        }
    }

    private ChatReply AskAndLog(IChatModel model, string apiKey, ChatRequest request, int round, Action<string> onText)
    {
        var askedAt = clock.Now;
        DateTimeOffset? firstTextAt = null;
        log.Detail($"round {round}: asking {request.Model}, {request.Instructions.Length} characters of instructions, {request.Messages.Sum(LengthOf)} of messages, "
            + $"tools offered: {(request.Tools.Count == 0 ? "none" : string.Join(", ", request.Tools.Select(tool => tool.Name)))}");
        try
        {
            var reply = model.Ask(apiKey, request, bit =>
            {
                firstTextAt ??= clock.Now;
                onText(bit);
            });
            var firstText = firstTextAt is { } at ? $"first words after {Seconds(at - askedAt)}" : "no text";
            log.Detail($"round {round}: ended {reply.Ended} after {Seconds(clock.Now - askedAt)}, {firstText}, {reply.TokensOut} tokens out, {reply.ToolCalls.Count} tool call(s)");
            return reply;
        }
        catch
        {
            log.Detail($"round {round}: failed after {Seconds(clock.Now - askedAt)}");
            throw;
        }
    }

    private static int LengthOf(ChatMessage message) => message switch
    {
        PilotMessage pilot => pilot.Text.Length,
        GuideMessage guide => guide.Text.Length,
        ToolRound round => round.Said.Length + round.Results.Sum(result => result.Answer.Length),
        _ => 0,
    };

    private static string Seconds(TimeSpan time) => string.Create(CultureInfo.InvariantCulture, $"{time.TotalSeconds:F1} s");

    /// <summary>Without the pilot's name: a small model that sees it in the greeting says it in every answer after that.</summary>
    private void Remember(string said, string answer)
    {
        history.Add(("user", said));
        history.Add(("assistant", WithoutName(answer, settings.Current.PilotName)));
        history.RemoveRange(0, Math.Max(0, history.Count - settings.Current.RememberedExchanges * MessagesInOneExchange));
    }

    private static string WithoutName(string answer, string pilotName) =>
        pilotName.Length == 0 ? answer : Regex.Replace(answer, $@",?\s*\b{Regex.Escape(pilotName)}\b", "");

    private void StartTopic(bool isCertain) => topic = new Topic(facts?.Sent ?? [], MessagesInOneExchange, isCertain);

    private void LogAnswer(TurnSummary done, SpokenAnswer speech, bool isEmptyOnPurpose)
    {
        var names = speech.NamesWithIpa;
        log.Write($"Tour guide: {done.Model}, {done.Calls} call(s), tools: {(done.Tools.Count == 0 ? "none" : string.Join(", ", done.Tools))}, "
            + $"ended: {done.Ended}, {speech.Text.Length} characters, {names.Count} name(s) with IPA"
            + (speech.Text.Length > 0 || isEmptyOnPurpose ? "" : ", got no text"));
        if (names.Count > 0)
        {
            log.Conversation($"names with IPA: {string.Join(", ", names.Distinct())}");
        }
    }

    private string? LastAnswer() => history.LastOrDefault(message => message.Role == "assistant").Text;

    /// <summary>"Say that again": the last answer word for word, straight from the history, without asking the AI.</summary>
    private string Repeat(string answer)
    {
        FirstTextAt = clock.Now;
        IsFromWikipedia = false;
        foreach (var sentence in SentenceSplitter.Split(answer).Where(sentence => sentence.Trim().Length > 0))
        {
            if (WasInterrupted)
            {
                break;
            }

            voice.Say(sentence);
        }

        log.Write($"Tour guide: repeated the last answer, no call, {answer.Length} characters");
        return answer;
    }

    private ToolResult Run(ToolCall call, GuideBook guideBook)
    {
        var startedAt = clock.Now;
        var answer = toolbox.Run(call.Name, call.Arguments, guideBook);
        log.Detail($"tool {call.Name}: took {Seconds(clock.Now - startedAt)}, answered {answer.Length} characters");
        log.Conversation($"tool {call.Name} answered: {(answer.Length > LongestToolResultInLog ? answer[..LongestToolResultInLog] + "…" : answer)}");
        return new ToolResult(call, answer);
    }

    private void LogWhatWasSaid(int round, ChatReply reply, string text)
    {
        var tools = string.Join(", ", reply.ToolCalls.Select(call => $"({call.Name}, {call.Arguments.ToJsonString()})"));
        log.Conversation($"round {round}: text: '{NameMarkup.Plain(NameMarkup.WithoutLooseIpa(text))}', tools: [{tools}]");
    }

    private static ChatMessage Message((string Role, string Text) message) =>
        message.Role == "user" ? new PilotMessage(message.Text) : new GuideMessage(message.Text);

    /// <summary>Only a whole request to repeat, like "sorry, say that again?" or "what?"; "tell me again about the castle" is a new question.</summary>
    [GeneratedRegex(@"^\W*(?:(?:sorry|pardon|guide)\W+)*(?:(?:can|could|would) you\s+)?(?:please\s+)?(?:say (?:that|it) again|repeat(?: (?:that|it|yourself|the last bit))?(?: again)?|come again|one more time|what (?:was that|did you (?:just )?say)|sorry|pardon(?: me)?|huh|what)\W*(?:please\W*)?(?:guide\W*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex RepeatRequest();

    private sealed record TurnSummary(string Model, int Calls, IReadOnlyList<string> Tools, string Ended);
}
