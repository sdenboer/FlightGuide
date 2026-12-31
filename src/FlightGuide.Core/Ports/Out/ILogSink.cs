namespace FlightGuide.Core.Ports.Out;

/// <summary>Where the activity log goes besides the page: the console window and a file. Without debug mode the file only gets failures.</summary>
public interface ILogSink
{
    void Write(string line);

    /// <summary>Extra detail for the log file only, in debug mode. Never what the pilot or the guide says.</summary>
    void WriteDetail(string line);

    /// <summary>Something that went wrong, for the log file, also without debug mode.</summary>
    void WriteFailure(string line);

    /// <summary>What the pilot or the guide says, for the log file only, when "Debug conversation" is on too.</summary>
    void WriteConversation(string line);
}
