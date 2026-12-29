namespace FlightGuide;

/// <summary>FlightGuide cannot start, and the message says what you can do about it.</summary>
internal sealed class CannotStartException(string message, Exception? cause = null) : Exception(message, cause);
