using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>What the pilot gets instead of an answer: always the same sentence for the same kind of failure, so it needs no AI.</summary>
/// <param name="Sentence">For the voice.</param>
/// <param name="InShort">For the pages, which have room for a few words.</param>
internal sealed record SpokenFailure(string Sentence, string InShort)
{
    public static readonly SpokenFailure NotUnderstood = new("Sorry, I didn't catch that.", "Didn't catch that");

    public static readonly SpokenFailure SomethingElse = new("Sorry, something went wrong. Please ask again.", "Something went wrong");

    /// <summary>The sim is not running, or is in its menu.</summary>
    public static readonly SpokenFailure NoFlight = new("Let's get in the plane first, then we'll talk.", "No flight yet");

    public static readonly SpokenFailure NothingToTell = new("Sorry, I have nothing to tell right now.", "Nothing to tell right now");

    /// <summary>The HTTP status that every AI answers with when you have used up its limit.</summary>
    private const int TooManyRequests = 429;

    private static readonly SpokenFailure LimitReached = new("Sorry, the AI's limit is reached. Try again later.", "AI limit reached");
    public static readonly SpokenFailure KeyRefused = new("Sorry, the AI refuses your key. Check it in the settings.", "AI refuses your key");
    private static readonly SpokenFailure NoConnection = new("Sorry, I can't reach the AI. Check your internet connection.", "No connection to the AI");

    public static SpokenFailure Of(Exception problem) => problem switch
    {
        ChatModelException { Status: TooManyRequests } => LimitReached,
        ChatModelException { IsKeyRefused: true } => KeyRefused,
        ChatNotReachableException or TimeoutException => NoConnection,
        _ => SomethingElse,
    };
}
