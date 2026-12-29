namespace FlightGuide.Core.Ports.Out;

/// <summary>The sim is not running, or has no flight loaded yet. The message says why, for the log.</summary>
public sealed class SimNotAvailableException(string message) : Exception(message);
