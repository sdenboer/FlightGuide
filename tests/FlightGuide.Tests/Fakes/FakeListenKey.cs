using FlightGuide.Core.Services.Conversation;


namespace FlightGuide.Tests.Fakes;

internal sealed class FakeListenKey : IListenKey
{
    public bool Listening { get; set; } = true;

    public int Presses { get; private set; }

    public int Releases { get; private set; }

    public bool IsListening() => Listening;

    /// <summary>What goes wrong when the recording starts, or null.</summary>
    public Exception? Problem { get; set; }

    public void Press()
    {
        if (Problem is not null)
        {
            throw Problem;
        }

        Presses++;
    }

    public void Release() => Releases++;
}
