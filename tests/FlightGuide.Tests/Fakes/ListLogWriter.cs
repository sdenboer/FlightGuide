using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

/// <summary>Remembers the log. The voice writes from two threads at once.</summary>
internal sealed class ListLogWriter : ILogSink
{
    private readonly Lock gate = new();

    public List<string> Lines { get; } = [];

    public List<string> Details { get; } = [];

    public List<string> Conversation { get; } = [];

    public List<string> Failures { get; } = [];

    public void Write(string line) => Add(Lines, line);

    public void WriteDetail(string line) => Add(Details, line);

    public void WriteFailure(string line) => Add(Failures, line);

    public void WriteConversation(string line) => Add(Conversation, line);

    private void Add(List<string> lines, string line)
    {
        lock (gate)
        {
            lines.Add(line);
        }
    }
}
