using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

internal sealed class FakeKeyboard : IKeyboard
{
    public HashSet<int> Down { get; } = [];

    public KeyCombination? NextKeys { get; set; }

    /// <summary>What goes wrong when it is asked for a key, or null.</summary>
    public Exception? Problem { get; set; }

    public bool IsDown(int keyCode) => Problem is null ? Down.Contains(keyCode) : throw Problem;

    /// <summary>What happens while someone chooses a key.</summary>
    public Action? WhileWaiting { get; set; }

    public KeyCombination? NextKeysPressed(TimeSpan giveUpAfter)
    {
        WhileWaiting?.Invoke();
        return NextKeys;
    }
}
