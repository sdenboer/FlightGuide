using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>The guide without generative AI: FlightGuide's own sentence, and then the start of the Wikipedia text, word for word.</summary>
public sealed partial class ChatTurn
{
    private const int SentencesFromWikipedia = 3;

    /// <summary>Is the latest answer read from Wikipedia? Then its licence wants that to be said with it.</summary>
    public bool IsFromWikipedia { get; private set; }

    /// <summary>Empty when you have passed the place. Without an English text only the opening: the voice speaks nothing else.</summary>
    private string ReadAbout(Story story)
    {
        var opening = guide.OpeningNow(story);
        WasTooLate = opening is null;
        return opening is null ? "" : SayWordForWord(opening, FromWikipedia(story));
    }

    private string ReadAbout(ListedPlace place)
    {
        var sentences = SpokenArticle.BeginningOf(facts?.EnglishIntroductionOfSelected(place) ?? "", SentencesFromWikipedia);
        return SayWordForWord(sentences.Count > 0 ? null : WhereItIs(place), sentences);
    }

    private IReadOnlyList<string> FromWikipedia(Story story) => story.Chapter is { } chapter
        ? SpokenArticle.BeginningOf(chapter.Article.IsEnglish ? chapter.Beginning : "", SentencesFromWikipedia)
        : [.. story.Places.SelectMany(place => SpokenArticle.BeginningOf(facts?.EnglishIntroductionOf(place) ?? "", SentencesFromWikipedia))];

    /// <param name="ownSentence">What FlightGuide says itself first, or null.</param>
    private string SayWordForWord(string? ownSentence, IReadOnlyList<string> fromWikipedia)
    {
        var speech = StartAnswer(mayStaySilent: false);
        if (ownSentence is not null)
        {
            speech.Say(ownSentence);
        }

        foreach (var sentence in fromWikipedia)
        {
            speech.Say(sentence);
        }

        IsFromWikipedia = fromWikipedia.Count > 0;
        log.Write($"Tour guide: no AI, {(IsFromWikipedia ? "read from Wikipedia" : "no text from Wikipedia")}, {speech.Text.Length} characters");
        log.Conversation($"read aloud: '{NameMarkup.Plain(speech.Text)}'");
        return speech.Text;
    }
}
