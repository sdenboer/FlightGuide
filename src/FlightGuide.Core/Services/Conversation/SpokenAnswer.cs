using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>One answer on its way to the voice: the text comes in bits, and each sentence is said as soon as it is finished.</summary>
/// <param name="mayStaySilent">The guide speaks up unasked, and may answer SKIP to say nothing.</param>
/// <param name="opening">What FlightGuide says itself first, together with the first sentence: without an answer it is not said either.</param>
/// <param name="isInterrupted">Whether the pilot cut this answer off: then nothing more is said.</param>
internal sealed class SpokenAnswer(
    ITextToSpeech voice, Lazy<LocalNamePronunciation>? localNames, IPronouncer? pronouncer, bool mayStaySilent, Func<string?>? opening, Func<bool> isInterrupted)
{
    private const string SkipAnswer = "SKIP";

    private readonly List<string> spoken = [];
    private readonly List<string> namesWithIpa = [];
    private string unfinished = "";
    private int spokenBeforeThisRound;

    /// <summary>Everything said so far.</summary>
    public string Text => string.Join(' ', spoken.Select(sentence => sentence.Trim())).Trim();

    /// <summary>You had passed the place before the first sentence: then nothing is said.</summary>
    public bool IsTooLate { get; private set; }

    public string SaidThisRound => string.Join(' ', spoken.Skip(spokenBeforeThisRound));

    /// <summary>Each name with its IPA and where that came from, for the log.</summary>
    public IReadOnlyList<string> NamesWithIpa => namesWithIpa;

    /// <summary>The AI is asked again, after its tools.</summary>
    public void StartRound() => spokenBeforeThisRound = spoken.Count;

    public void Add(string bit)
    {
        var sentences = SentenceSplitter.Split(unfinished + bit);
        foreach (var sentence in sentences[..^1])
        {
            Say(sentence);
        }

        unfinished = sentences[^1];
    }

    /// <summary>
    /// The guide may stop halfway through a sentence to look something up. That half is dropped, unsaid, so after the tool it carries on
    /// with a whole one instead of thinking it's done.
    /// </summary>
    public void DropUnfinishedSentence() => unfinished = "";

    /// <summary>The text is complete: says what is left.</summary>
    public void Finish()
    {
        if (unfinished.Trim().Length > 0)
        {
            Say(unfinished);
        }

        unfinished = "";
    }

    /// <summary>The whole word: a sentence about Skipton is not one.</summary>
    private static bool IsSkip(string sentence) =>
        sentence.StartsWith(SkipAnswer, StringComparison.OrdinalIgnoreCase)
        && (sentence.Length == SkipAnswer.Length || !char.IsLetter(sentence[SkipAnswer.Length]));

    /// <summary>One whole sentence.</summary>
    public void Say(string sentence)
    {
        if (IsTooLate || isInterrupted() || (mayStaySilent && IsSkip(sentence.Trim())))
        {
            return;
        }

        sentence = NameMarkup.WithoutLooseIpa(sentence);
        if (sentence.Trim().Length == 0)
        {
            return;
        }

        if (opening is not null && spoken.Count == 0)
        {
            if (opening() is not { } first)
            {
                IsTooLate = true;
                return;
            }

            SayAloud(first);
        }

        SayAloud(sentence);
    }

    private void SayAloud(string sentence)
    {
        if (pronouncer is not null)
        {
            sentence = LocalNamePronunciation.WithoutEnglishMarkup(sentence, pronouncer);
        }

        namesWithIpa.AddRange(NameMarkup.Pairs(sentence).Select(pair => $"{pair} (guide)"));
        if (localNames is not null && pronouncer is not null)
        {
            (sentence, var added) = localNames.Value.AddMissing(sentence, pronouncer);
            namesWithIpa.AddRange(added);
        }

        voice.Say(sentence);
        spoken.Add(sentence);
    }
}
