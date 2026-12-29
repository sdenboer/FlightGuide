using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>The words that go with the guide's voice, whatever it says: an answer, a story or an article.</summary>
public sealed class Subtitles(ITextToSpeech voice, IClock clock)
{
    public static readonly TimeSpan StaysAfterTheLastWord = TimeSpan.FromSeconds(2);

    /// <summary>The whole sentence the voice is saying now, or empty. The last one stays a moment, but not when the pilot cuts it off.</summary>
    public string Text()
    {
        if (voice.LatestSentence is not { } sentence || clock.Now - sentence.EndedAt >= StaysAfterTheLastWord)
        {
            return "";
        }

        return NameMarkup.Plain(sentence.Text);
    }
}
