namespace FlightGuide.Core.Ports.Out;

/// <summary>Wikipedia gave no text now. <paramref name="askAgainAfter"/> is how long it asks to wait, when it says so.</summary>
public sealed class ArticlesNotAvailableException(string message, TimeSpan? askAgainAfter = null) : Exception(message)
{
    public TimeSpan? AskAgainAfter => askAgainAfter;
}
