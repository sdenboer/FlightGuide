using System.Globalization;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>
/// The guide when FlightGuide itself talks, instead of Claude Desktop. In API mode it is a conversation. Hold the push-to-talk key and talk;
/// when you let go, Whisper writes down what you said, the AI you chose answers (knowing where you are) and the voice says it.
/// When it is quiet, the guide also speaks up by itself about a place that FlightGuide picks.
/// Without generative AI it does not listen: it only speaks up, and tells about a place you click, by reading from Wikipedia.
/// </summary>
public sealed class VoiceChat(
    ISettingsStore settings,
    ISecretStore secrets,
    ITourGuide guide,
    ChatTurn conversation,
    ArticleReader articleReader,
    ITranscriber ears,
    ITextToSpeech voice,
    IRecorder recorder,
    VoiceChatStatus session,
    ActivityLog log,
    IClock clock) : IListenKey
{
    private const int PlaceNamesForWhisper = 15;
    private const string SpeechDoesNotLoad = "Speech does not load, see Log";
    private const string ExampleMessage = "Hi there. I'm your tour guide. Pleased to meet you!";

    private static readonly TimeSpan WhenIdle = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan WhenNotListening = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan LookForAStoryEvery = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan AfterAProblem = TimeSpan.FromSeconds(3);

    /// <summary>Nobody asked for a story, so an AI that is away or has no quota left is not asked again every few seconds.</summary>
    private static readonly TimeSpan AfterAFailedStory = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan TryTheVoiceAgainEvery = TimeSpan.FromMinutes(1);

    private readonly PilotRecording pilot = new(recorder, conversation, settings, log, clock);
    private readonly SpeakingUp speakingUp = new(guide, conversation, articleReader, voice, settings, session, clock);
    private DateTimeOffset? waitingForSoundSince;                // when the pilot let go of the key, until the answer is heard
    private volatile string? refusedKey;                         // the AI did not accept this one
    private volatile MapMarker? selectedPlace;                    // the button on a selected place: waits for the loop, the latest click counts
    private volatile CommentaryType? askedCommentary;            // the key for it: waits for the loop
    private DateTimeOffset lookForAStoryAt = DateTimeOffset.MinValue;
    private DateTimeOffset voiceTriedAt = DateTimeOffset.MinValue;

    // ----- the push-to-talk key
    /// <summary>Also in the seconds after a problem: what is recorded then is answered when they are over.</summary>
    public bool IsListening() => settings.Current.AnswersThroughApi() && (session.Status.IsReadyOrThinking || IsAfterAProblem);

    /// <summary>Not when the speech models could not be loaded: then nobody can listen.</summary>
    private bool IsAfterAProblem => session.Status.Phase == GuidePhase.Problem && AreSpeechModelsLoaded;

    /// <summary>Without generative AI nobody listens, so Whisper is not needed.</summary>
    private bool AreSpeechModelsLoaded => voice.IsReady && (ears.IsReady || !settings.Current.UseAi);

    public void Press()
    {
        session.Problem = null;
        askedCommentary = null;
        pilot.Press();
    }

    public void Release() => pilot.Release();

    // ----- the Pause Commentary key
    /// <summary>Stops the guide and keeps it from talking by itself, or lets it again. It still answers questions.</summary>
    public void SwitchQuiet()
    {
        speakingUp.IsQuiet = !speakingUp.IsQuiet;          // before the interruption: a story that begins now sees it
        log.Write(speakingUp.IsQuiet ? "Tour guide: quiet until you press the Pause Commentary key again" : "Tour guide: may talk by itself again");
        if (!speakingUp.IsQuiet)
        {
            guide.GuideIsTalking(null);                          // the pauses start now, so it does not begin at once
            return;
        }

        speakingUp.StopShowing();
        var isAnswerComing = pilot.IsTalking || pilot.IsWaitingForAnAnswer || (session.Status.Phase == GuidePhase.Thinking && !voice.IsBusy);
        if (!isAnswerComing)
        {
            conversation.Interrupt();
        }
    }

    // ----- the keys for commentary
    /// <summary>
    /// Has the guide tell something of this type now, also while it is quiet. Does nothing while something else is about to be said, so
    /// pressing twice does not start two.
    /// </summary>
    public void TellNow(CommentaryType type)
    {
        if (!settings.Current.TalksItself() || !session.Status.IsReadyOrThinking || pilot.IsTalking || pilot.IsWaitingForAnAnswer || IsAboutToTalk)
        {
            return;
        }

        conversation.Interrupt();
        voice.ForgetFirstSound();
        askedCommentary = type;
    }

    private bool IsAboutToTalk =>
        askedCommentary is not null || ((session.Status.Phase == GuidePhase.Thinking || voice.IsBusy) && voice.FirstSoundAt is null);

    // ----- the button on a selected place
    /// <summary>Has the guide tell about this place as soon as it can. False when it cannot listen now, or is still thinking about an answer.</summary>
    public bool TellAbout(MapMarker place)
    {
        if (!settings.Current.TalksItself() || session.Status.Phase != GuidePhase.Ready)
        {
            return false;
        }

        conversation.Interrupt();
        selectedPlace = place;
        return true;
    }

    // ----- reading an article aloud
    /// <summary>Reads a section of a Wikipedia article aloud, instead of what the guide is saying. False when that cannot be done now.</summary>
    public bool ReadAloud(SectionBeingRead section, string title, string text)
    {
        if (!settings.Current.TalksItself() || session.Status.Phase != GuidePhase.Ready || voice.Problem is not null)
        {
            return false;
        }

        selectedPlace = null;                                    // the latest button counts
        return articleReader.Read(section, title, text, isPilotTalking: () => pilot.IsTalking);
    }

    public void StopReading() => articleReader.Stop();

    // ----- the loop
    /// <summary>Does what there is to do (an answer can take seconds) and says how long to wait before the next call.</summary>
    public TimeSpan Step()
    {
        if (Missing(settings.Current) is { } waitingFor)
        {
            session.Status = waitingFor;
            session.Problem = null;
            return WhenNotListening;
        }

        var hasAsked = false;
        try
        {
            if (!AreSpeechModelsLoaded)
            {
                LoadSpeechModels();
            }
            else if (voice.Problem is not null && !pilot.IsTalking && clock.Now - voiceTriedAt >= TryTheVoiceAgainEvery)
            {
                LoadTheVoice();
            }

            session.Status = GuideStatus.Ready;
            LogFirstSound();
            if (!settings.Current.UseAi)
            {
                pilot.Forget();                                  // recorded just before AI was switched off
            }

            if (pilot.Next() is { } recorded)
            {
                hasAsked = true;
                speakingUp.StopShowing();
                AnswerThePilot(recorded);
            }
            else if (TakeSelectedPlace() is { } selected)
            {
                hasAsked = true;
                speakingUp.StopShowing();
                TellAboutSelected(selected);
            }
            else if (askedCommentary is { } type && !pilot.IsTalking)
            {
                hasAsked = true;
                if (!TellAsked(type))
                {
                    return LookForAStoryEvery;
                }
            }
            else if (clock.Now >= lookForAStoryAt)
            {
                lookForAStoryAt = clock.Now + AfterAFailedStory;
                speakingUp.Step(pilot.IsTalking);
                lookForAStoryAt = clock.Now + LookForAStoryEvery;
            }

            return WhenIdle;
        }
        catch (Exception problem)
        {
            var failure = SpokenFailure.Of(problem);
            session.Status = new GuideStatus(GuidePhase.Problem, AreSpeechModelsLoaded ? failure.InShort : SpeechDoesNotLoad);
            if (failure == SpokenFailure.KeyRefused)
            {
                refusedKey = CurrentKey();
            }

            log.Write($"Tour guide (API): {problem.Message}");
            log.Failure("Tour guide (API)", problem);
            if (AreSpeechModelsLoaded)
            {
                Report(failure, outLoud: hasAsked);
            }

            return AfterAProblem;
        }
    }

    // ----- the page
    /// <summary>Until you fill in another key, or the AI answers after all.</summary>
    public bool IsKeyRefused() => refusedKey is { } refused && refused == CurrentKey();

    private string? CurrentKey() => settings.Current.Ai() is { } ai ? secrets.Load(ai.KeyName) : null;

    public VoiceChatState State() => session.State(new VoiceState(
        AreSpeechModelsLoaded,
        (settings.Current.UseAi ? ears.Problem : null) ?? voice.Problem,
        ears.Where,
        voice.IsBusy,
        articleReader.Reading,
        IsShowingSomethingElse ? null : speakingUp.Telling(),
        speakingUp.IsQuiet && settings.Current.TalksItself()));

    private bool IsShowingSomethingElse =>
        pilot.IsTalking || session.Status.Phase != GuidePhase.Ready || session.Problem is not null || articleReader.Reading is not null;

    public IReadOnlyList<string> GraphicsCards() => ears.GraphicsCards();

    public TestVoiceResult TestVoice()
    {
        try
        {
            voice.Load();
        }
        catch (Exception problem)
        {
            log.Failure("Test voice", problem);
            return new TestVoiceResult(false, problem.Message);
        }

        if (voice.Problem is { } whyItIsSilent)
        {
            return new TestVoiceResult(false, whyItIsSilent);
        }

        voice.Stop();
        voice.Say(session.LastReply() ?? ExampleMessage);
        return new TestVoiceResult(true, null);
    }

    /// <summary>Why the guide cannot talk with these settings, or null. Not a push-to-talk key: without one you can still click a place.</summary>
    private GuideStatus? Missing(GuideSettings now)
    {
        if (!now.TalksItself())
        {
            return GuideStatus.Off;
        }

        return now.Ai() is { } ai && secrets.Load(ai.KeyName).Length == 0 ? new GuideStatus(GuidePhase.NoKey, $"No {ai.Name} key") : null;
    }

    private void LoadSpeechModels()
    {
        session.Status = GuideStatus.Loading;
        if (settings.Current.UseAi)
        {
            ears.Load();
        }

        LoadTheVoice();
    }

    private void LoadTheVoice()
    {
        voice.Load();
        voiceTriedAt = clock.Now;
    }

    /// <summary>The place that waits, unless the pilot is talking. A press after this cuts off what the guide says next.</summary>
    private MapMarker? TakeSelectedPlace()
    {
        var place = selectedPlace;
        conversation.AnswerSince(conversation.Interruptions);    // before looking whether the pilot is talking, so no press is missed
        if (place is null || pilot.IsTalking)
        {
            return null;
        }

        Interlocked.CompareExchange(ref selectedPlace, null, place);
        return place;
    }

    private void AnswerThePilot(PilotRecording.Recorded recorded)
    {
        var (audio, heardAt, askedAt) = recorded;
        conversation.AnswerSince(askedAt);
        if (audio.Length < ITranscriber.SampleRate * settings.Current.ShortestSpeechSeconds)
        {
            log.Detail("push-to-talk: too short, a tap on the key");
            return;
        }

        if (!guide.CurrentGuideBook().IsOk())
        {
            Report(SpokenFailure.NoFlight, outLoud: true);
            return;
        }

        var said = ears.Transcribe(audio, PlaceNamesFromTheGuideBook());
        log.Detail($"heard {said.Length} characters in {PilotRecording.LengthOf(audio)} of audio");
        if (said.Length == 0)
        {
            Report(SpokenFailure.NotUnderstood, outLoud: true);
            return;
        }

        log.Conversation($"heard: '{said}'");

        AddToConversation(Speaker.You, said);
        if (conversation.WasInterrupted)
        {
            return;                                              // the pilot is already saying something else
        }

        session.Status = GuideStatus.Thinking;
        voice.ForgetFirstSound();
        var thinkingAt = clock.Now;
        Answered(conversation.Turn(said));
        log.Detail($"answer: heard in {Seconds(thinkingAt - heardAt)}, first words after {SecondsSince(thinkingAt, conversation.FirstTextAt)}, "
            + $"complete after {Seconds(clock.Now - thinkingAt)}");
        waitingForSoundSince = heardAt;
    }

    private void Answered(string answer)
    {
        session.Problem = null;
        refusedKey = null;
        AddToConversation(Speaker.Guide, answer.Length > 0 ? answer : VoiceChatStatus.EmptyAnswer, isFromWikipedia: conversation.IsFromWikipedia);
        speakingUp.Talking(null);
        if (answer.Length == 0)
        {
            Report(SpokenFailure.SomethingElse, outLoud: true);
        }
    }

    /// <summary>Tells why there is no answer. A failed story is not told out loud: nobody asked for it.</summary>
    private void Report(SpokenFailure failure, bool outLoud)
    {
        if (conversation.WasInterrupted)
        {
            return;                                              // the pilot is already saying something else
        }

        session.Problem = failure.InShort;
        if (!outLoud || voice.Problem is not null)
        {
            return;
        }

        try
        {
            voice.Say(failure.Sentence);
        }
        catch (Exception problem)
        {
            log.Failure("Telling what went wrong", problem);     // the voice itself may be what failed: the guide goes on without it
        }
    }

    /// <summary>The voice starts a moment after the answer is complete, so this looks again at every step.</summary>
    private void LogFirstSound()
    {
        if (waitingForSoundSince is not { } letGoAt)
        {
            return;
        }

        if (voice.FirstSoundAt is { } soundAt)
        {
            log.Detail($"answer: first sound {Seconds(soundAt - letGoAt)} after you let go of the key");
            waitingForSoundSince = null;
        }
        else if (!voice.IsBusy)
        {
            waitingForSoundSince = null;                         // cut off before it made a sound
        }
    }

    /// <summary>False while the Wikipedia text for it is still on its way.</summary>
    private bool TellAsked(CommentaryType type)
    {
        session.Status = GuideStatus.Thinking;
        askedCommentary = null;
        var story = guide.NextStory(type);
        if (story is not null && !conversation.IsReadyFor(story))
        {
            askedCommentary = type;
            return false;
        }

        speakingUp.StopShowing();
        if (story is null || !speakingUp.Tell(story))
        {
            Report(SpokenFailure.NothingToTell, outLoud: true);
        }

        return true;
    }

    private void TellAboutSelected(MapMarker selected)
    {
        if (guide.PlaceNow(selected) is not { } place)
        {
            log.Write("Tour guide: no flight, so nothing to tell about the selected place.");
            return;
        }

        AddToConversation(Speaker.You, ChatTurn.QuestionAbout(place));
        voice.ForgetFirstSound();
        session.Status = GuideStatus.Thinking;
        var answer = conversation.TellAbout(place);
        Answered(answer);
        if (answer.Length > 0)
        {
            guide.MarkTold(new Story([place], IsFiller: false));
        }
    }

    /// <summary>
    /// Place names from the guide book, so Whisper writes "Kasteel de Haar" and not "castle the hard". The towns and the cities in
    /// view first: those are what the pilot names most ("Apeldoorn", not "Aepoldorn").
    /// </summary>
    private string PlaceNamesFromTheGuideBook()
    {
        var guideBook = guide.CurrentGuideBook();
        var names = new[] { guideBook.NearbyTowns, guideBook.Recommendations, guideBook.AheadNow, guideBook.Around, guideBook.AheadCourse, guideBook.Passed }
            .SelectMany(list => list ?? [])
            .Select(place => place.Name)
            .Distinct()
            .Take(PlaceNamesForWhisper);
        return string.Join(", ", names);
    }

    private void AddToConversation(Speaker who, string text, bool isFromWikipedia = false) =>
        session.AddLine(who, NameMarkup.Plain(text), clock.Now.ToString("HH:mm"), isFromWikipedia: isFromWikipedia);

    private static string Seconds(TimeSpan time) => string.Create(CultureInfo.InvariantCulture, $"{time.TotalSeconds:F1} s");

    private static string SecondsSince(DateTimeOffset start, DateTimeOffset? moment) => moment is { } at ? Seconds(at - start) : "-";
}
