namespace FlightGuide.Core.Ports.Out;

/// <summary>Where the activity log goes besides the page: the console window and, in debug mode, a file.</summary>
public interface ILogSink
{
    /// <summary>In debug mode.</summary>
    bool WantsDetail { get; }

    void Write(string line);

    /// <summary>Extra detail for the log file only, in debug mode. Never what the pilot or the guide says.</summary>
    void WriteDetail(string line);

    /// <summary>What the pilot or the guide says, for the log file only, when "Debug conversation" is on too.</summary>
    void WriteConversation(string line);
}
