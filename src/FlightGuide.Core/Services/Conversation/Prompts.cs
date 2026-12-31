using System.Text.Json;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>What the AI is sent next to the instructions: the guide book, the Wikipedia texts and the question, with the reminders a small model needs.</summary>
internal static class Prompts
{
    private const string PointOutMarker = "[Point out]";
    private const string GuideBookMarker = "[Guide book]";
    private const string FactsMarker = "[Facts]";
    private const string SelectedMarker = "[Selected place]";

    /// <summary>Not "[Pilot]": a small model then talks about "the pilot" instead of to me.</summary>
    private const string QuestionMarker = "[I say]";

    private const string Sentences = "{sentences}";
    private const string FewSentences = "two";
    private const string MoreSentences = "about five";

    /// <summary>A text shorter than this has too little for a longer answer: a small model then makes up the rest.</summary>
    private const int ShortTextCharacters = 600;

    private const string SideMarker = "[That side]";

    /// <summary>Said here and not in the long instructions: a small model otherwise names a place from the other side.</summary>
    private const string NothingOnThatSide =
        "no place in the guide book. Use look with that clock position. If that finds nothing either, say you can't spot anything special there. "
        + "Never say that a place from the guide book is on this side.";

    /// <summary>
    /// Next to each question, because a small model forgets the rule at the end of the long instructions:
    /// the voice says a local name the local way only when the guide writes its IPA.
    /// </summary>
    private const string NamesReminder =
        "(Remember: write every local place name with how the locals say it, like [Nieuwegein](/nˈiʋəɣɛin/) or [Lek](/lɛk/); "
        + "the voice needs it and never reads the symbols out. English names such as The Hague stay plain.)";

    /// <summary>
    /// Also next to each question: a small model turns every answer into a tour of what is ahead, even for a joke, and every "what's that?"
    /// into a long story.
    /// </summary>
    private const string StayOnTopicReminder =
        "(Answer what I asked. For \"what's that?\" or \"tell me about this area\": four or five sentences, no more. Take your time only for a story "
        + "or when I want more. If it isn't about the flight or what's outside, answer only that: "
        + "no place, no landmark, nothing coming up ahead.)";

    /// <summary>Only with web search, next to a question: a small model otherwise stays vague instead of searching.</summary>
    public const string SearchBeforeGuessing =
        "(If [Facts] and the guide book don't answer my question, use web_search at once. Don't guess, stay vague or offer to look it up.)";

    /// <summary>
    /// Next to "tell me more": a small model otherwise goes on to the next place, or makes up the rest when the text runs out. It has to say
    /// "about a place", because the pilot can also want more of a joke.
    /// </summary>
    public const string GoOn =
        "(Go on about what you just told me. Don't switch to another place. Everything you tell about a place must be in [Facts]: pick what you haven't told me yet. "
        + "Nothing from memory, also when you're sure of it: no extra dates, names, numbers, causes or details. When that runs out, just stop, without saying so. "
        + "Only if there was nothing new at all, say in a few words that that's all there is to this place. Never mention facts or the guide book, or how much you know.)\n\n";

    /// <summary>Without the closing bracket, so the sassy guide can add to it.</summary>
    public const string OnlyFromTheTextsRule =
        "(If you tell something about a place, all of it must be in [Facts], the guide book or a tool's answer. "
        + "Nothing from memory, also when you're sure of it: no extra names, dates, numbers, causes or details.";

    /// <summary>Next to every other question that comes with texts: the same rule in the long instructions is forgotten too often.</summary>
    public const string OnlyFromTheTexts = OnlyFromTheTextsRule + ")\n\n";

    /// <summary>
    /// FlightGuide says where a sight is, from the place where you are when the voice starts: by then the AI's words would be old.
    /// Two sights have their own request below; the sentence about them stays here because this text was tested as it is.
    /// </summary>
    private const string SightReminder =
        "(I have just heard the name of the place in [Point out], on which side it is and how far away. So give no direction and no "
        + "distance, do not tell me where to look, and do not begin with the name again. Only when there are two places: one sentence "
        + "about each, and that sentence begins with its name. Say what it is, and then the one thing from "
        + "[Facts] that a passenger would still remember tonight. Only when [Facts] says what it looks like from outside, "
        + "its colour, shape, height or towers, start with that, so I can pick it out. Otherwise say nothing about its looks. "
        + "One or two sentences in all, in your own spoken words, and everything from [Facts], no stronger than the text. "
        + "Nothing true to tell? Then answer with just SKIP. Never mention facts, the guide book or a text.)\n\n";

    /// <summary>For two sights at once. Their names are written out: otherwise a small model leaves them out, or tells about only one.</summary>
    private static string TwoSightsReminder(string first, string second) =>
        "(You have just said the names of the two places in [Point out], on which side they are and how far away. Go on from there "
        + $"with two sentences: the first begins with \"{first}\" and is only about that place, the second begins with "
        + $"\"{second}\" and is only about that one. For each, say what it is and the one thing from "
        + "[Facts] that a passenger would still remember tonight. No direction, no distance, and nothing about where to look. "
        + "Only when [Facts] says what it looks like from outside, its colour, shape, height or towers, start with that, so I can "
        + "pick it out. Otherwise say nothing about its looks. Use your own spoken words, and everything is from [Facts], no stronger than "
        + "the text. Nothing true to tell? Then answer with just SKIP. Never mention facts, the guide book or a text.)\n\n";

    /// <summary>
    /// A region has no side to look at, and its article is mostly about government and numbers. From a short article a small model
    /// otherwise makes up a view, a cause or where the name comes from.
    /// </summary>
    private static string RegionReminder(string opening) =>
        $"(I have just heard: \"{opening}\" So I know which region this is about. We are flying over it, it is not a "
        + "place to look at: give no direction or distance. Retell the one thing from [Facts] that a passenger would "
        + "still remember tonight: something that happened here, or that lives here, with the names the text gives. Two "
        + "sentences, three at most. Every sentence retells what [Facts] says, in your own spoken words and no stronger: \"may\", "
        + "\"about\" and \"is thought\" stay, and a reason, a comparison or a view that the text does not give stays out. "
        + "After the last fact you stop. For example, when the text says \"The last known thylacine, a striped "
        + "marsupial, died in Hobart Zoo in 1936. Hunting is thought to have been the main cause\", you say: \"The last "
        + "thylacine that anyone knew of died here in Tasmania, in Hobart Zoo, in 1936. It was a marsupial with "
        + "stripes, and it's thought that hunting did most of the damage.\" If nothing happens in the text, tell only "
        + "its most telling detail, just as plainly, in one sentence. Size, area, population and rank only if there is "
        + "nothing better. Never say what you picked, and never mention facts, the guide book or a text.)\n\n";

    /// <summary>
    /// For the long story about something that happened. The model gets the whole article. Without the example it retells the article, and
    /// without "must all be in the text" it makes up a scene to begin with.
    /// </summary>
    private static string EventReminder(string opening) =>
        "(It is quiet around us, so tell me a true story from this part of the world, the one in [Facts], the way "
            + $"a born storyteller does. I have just heard: \"{opening}\" So say nothing about where it lies from here, and "
            + "nothing about looking out for it: it is too far away to see. Go straight into the story. Open in the "
            + "middle of a moment that [Facts] itself describes: the person, what they do and where they are must all "
            + "be in the text. If the text describes no such moment, start plainly with what happened. The year and the "
            + "place come right after that. Stay with that one person or group: what they wanted, what stood in the "
            + "way, the moment it turned. Keep how it ended for the end, and stop at the strongest true fact.\n"
            + "For example, from \"In the early hours of 7 September 1838, Grace Darling, a lighthouse keeper's "
            + "daughter, spotted from a window the wreck and survivors of the paddle steamer Forfarshire on a rocky "
            + "island nearby. She and her father judged the weather too rough for the lifeboat and took a rowing boat, "
            + "a long way round of nearly a mile. She kept the boat steady while he helped four men and one woman into "
            + "it. He then went back with three of the rescued men for four more. The lifeboat had set out after all, "
            + "but arrived after the rescue.\" comes: \"A young woman looks out of a lighthouse window, and sees people "
            + "on a rock in the sea. It is September 1838, very early in the morning. Their ship has been wrecked. And "
            + "the sea looks too rough for the lifeboat. So Grace Darling and her father take a rowing boat, the long "
            + "way round, nearly a mile. He helps people in. She keeps the boat steady. Four men. One woman. But there "
            + "are more. So he goes back, with three of the men they have just saved, and brings in the last four. And "
            + "the lifeboat? It did come. By then the rock was empty.\"\n"
            + "Two or three details I can picture, rather than numbers and titles. About 120 words, in short spoken "
            + "sentences, now and then a very short one. The tension comes only from what you choose and what you keep "
            + "for last: everything is from [Facts], in your own words, in the order in which it happened, and just as "
            + "sure or unsure as the text: its \"probably\", \"about\", \"many\", \"most\" and \"partly\" belong in the story. A "
            + "reason, a feeling or a detail that the text does not give stays out. No announcement, and never a word "
            + "about facts, the guide book or a text.)\n\n";

    /// <summary>A ruin or a ghost town has nobody to follow: asked for a story, a small model makes up people.</summary>
    private static string PlaceWithAPastReminder(string opening) =>
        $"(It is quiet around us, so tell me about the place in [Facts]. I have just heard: \"{opening}\" So say "
            + "nothing about where it lies from here, and nothing about looking out for it: it is too far away to see. "
            + "Tell it short and plainly, in three or four spoken sentences: what it was, the one thing from its past "
            + "that a passenger would still remember tonight, and what became of it. Everything is from [Facts], in "
            + "your own words and just as sure or unsure as the text: its \"probably\", \"about\", \"many\" and \"most\" stay. "
            + "No made-up people or scenes, and no reason that the text does not give. No announcement, and never a "
            + "word about facts, the guide book or a text.)\n\n";

    /// <summary>At the very end, because a model that does not think first otherwise says its plan out loud: "The pilot wants a story, so I'll...".</summary>
    private const string StartRightAway =
        "(I hear every word you write, from the first one. So start right in the story or the answer itself, in your own voice as my guide.)";

    /// <param name="aboutThePlaces">What the AI must know about the places before the question; may be empty.</param>
    public static string ForQuestion(
        string guideBookJson, string texts, string aboutThePlaces, string said, bool canSearchWeb = false, bool isSassy = false)
    {
        var search = canSearchWeb ? $"{SearchBeforeGuessing} " : "";
        var reminders = isSassy ? SassyPrompts.AfterQuestion(search) : $"{StayOnTopicReminder} {search}{NamesReminder} {StartRightAway}";
        return $"{Background(guideBookJson, texts, isSassy)}{SourceNames.For(aboutThePlaces, isSassy)}{QuestionMarker}\n{said}\n\n{SourceNames.For(reminders, isSassy)}";
    }

    public static string ForSpeakingUp(string guideBookJson, string texts, Story story, bool isSassy = false)
    {
        var places = JsonSerializer.Serialize(story.Places.Select(WithoutWhereItIs), PageJson.Options);
        var reminders = isSassy ? $"{SassyReminderFor(story)}{SassyPrompts.LastNamesReminder}" : $"{ReminderFor(story)}{NamesReminder}";
        return $"{Background(guideBookJson, texts, isSassy)}{PointOutMarker}\n{places}\n\n{SourceNames.For(reminders, isSassy)}";
    }

    private static ListedPlace WithoutWhereItIs(ListedPlace place) => place with { DistNm = null, Clock = null, Side = null };

    private static string ReminderFor(Story story) => (story.Chapter?.Topic, story.Opening) switch
    {
        (PastArticle.Event or PastArticle.Battle, { } opening) => EventReminder(opening),
        (PastArticle.PlaceWithAPast, { } opening) => PlaceWithAPastReminder(opening),
        ({ }, { } opening) => RegionReminder(opening),
        _ when story.Places is [var first, var second] => TwoSightsReminder(first.Name, second.Name),
        _ => SightReminder,
    };

    private static string SassyReminderFor(Story story) => (story.Chapter?.Topic, story.Opening) switch
    {
        (PastArticle.Event or PastArticle.Battle, { } opening) => SassyPrompts.Event(opening),
        (PastArticle.PlaceWithAPast, { } opening) => SassyPrompts.PlaceWithAPast(PlaceWithAPastReminder(opening)),
        ({ }, { } opening) => SassyPrompts.Region(opening),
        _ when story.Places is [var first, var second] => SassyPrompts.TwoSights(first.Name, second.Name),
        _ => SassyPrompts.Sight,
    };

    /// <summary>The request comes last: that is what a small model holds on to best.</summary>
    /// <param name="request">The text of selected_place.txt, or its sassy one.</param>
    public static string ForSelectedPlace(string guideBookJson, string text, ListedPlace place, string request, bool isSassy)
    {
        var sentences = text.Length < ShortTextCharacters ? FewSentences : MoreSentences;
        var names = isSassy ? SassyPrompts.LastNamesReminder : NamesReminder;
        return $"{Background(guideBookJson, text, isSassy)}{SelectedMarker}\n{JsonSerializer.Serialize(place, PageJson.Options)}\n\n{names}\n\n"
            + $"{QuestionMarker}\n{SourceNames.For(request, isSassy).Replace(Sentences, sentences, StringComparison.Ordinal)}";
    }

    public static string JustSelected(ListedPlace place) =>
        $"(You just told me about {place.Name}, the place I selected on my screen. If I ask for more, it is about that place.)\n\n";

    /// <summary>Next to a question about one side: the places there, so the AI does not have to search the guide book. Empty when no side is asked about.</summary>
    public static string PlacesOnAskedSide(GuideBook guideBook, string said)
    {
        if (!guideBook.IsOk() || AskedSide.In(said) is not { } side)
        {
            return "";
        }

        var places = FactPicker.OnSide(guideBook, side);
        var found = places.Count == 0 ? NothingOnThatSide : JsonSerializer.Serialize(places, PageJson.Options);
        return $"{SideMarker}\n{side.Words}: {found}\n\n";
    }

    private static string Background(string guideBookJson, string texts, bool isSassy) =>
        $"{SourceNames.For(GuideBookMarker, isSassy)}\n{guideBookJson}\n\n" + (texts.Length > 0 ? $"{SourceNames.For(FactsMarker, isSassy)}\n{texts}\n\n" : "");
}
