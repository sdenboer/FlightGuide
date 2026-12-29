namespace FlightGuide.Core.Ports.Out;

/// <summary>How the locals say a name, in IPA, worked out by a speech engine for that language (espeak-ng).</summary>
public interface IPronouncer
{
    /// <summary>The IPA of the text in the language ("nl", "de", ...), without slashes; null when it cannot tell.</summary>
    string? Ipa(string text, string language);
}
