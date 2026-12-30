namespace FlightGuide.Core.Ports.Out;

/// <summary>How names are said: what the voice already knows in English, and how the locals say the rest (espeak-ng).</summary>
public interface IPronouncer
{
    /// <summary>The IPA of the text in the language ("nl", "de", ...), without slashes; null when it cannot tell.</summary>
    string? Ipa(string text, string language);

    /// <summary>Whether the voice's English dictionary has the word, so it can say it without help.</summary>
    bool IsEnglishWord(string word);
}
