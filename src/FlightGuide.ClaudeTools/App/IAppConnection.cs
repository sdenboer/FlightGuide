namespace FlightGuide.ClaudeTools.App;

/// <summary>The running FlightGuide app, which owns all the data. The tools only ask it.</summary>
internal interface IAppConnection
{
    /// <summary>The answer text of a GET. Throws <see cref="AppNotRunningException"/> or <see cref="AppFailedException"/>.</summary>
    string Get(string pathAndQuery);
}

/// <summary>Nothing answers at the app's address: FlightGuide is not running.</summary>
internal sealed class AppNotRunningException(Exception inner) : Exception("FlightGuide is not running", inner);

/// <summary>The app answered, but with a failure; the message is what it said.</summary>
internal sealed class AppFailedException(string message) : Exception(message);
