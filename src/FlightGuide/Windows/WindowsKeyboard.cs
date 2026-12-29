using System.Runtime.InteropServices;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Windows;

internal sealed class WindowsKeyboard : IKeyboard
{
    private const int Escape = 0x1B;
    private const int HighestKeyCode = 254;
    private const short IsDownBit = unchecked((short)0x8000);
    private static readonly TimeSpan CheckEvery = TimeSpan.FromMilliseconds(20);

    /// <summary>The mouse buttons are no keys for push-to-talk.</summary>
    private static readonly HashSet<int> MouseButtons = [0x01, 0x02, 0x04, 0x05, 0x06];

    public bool IsDown(int keyCode) => (GetAsyncKeyState(keyCode) & IsDownBit) != 0;

    public KeyCombination? NextKeysPressed(TimeSpan giveUpAfter)
    {
        var picker = new KeyCombinationPicker(KeysDown());
        var end = DateTime.UtcNow + giveUpAfter;
        while (DateTime.UtcNow < end)
        {
            if (picker.Look(KeysDown()) is { } pressed)
            {
                return pressed.Codes.Contains(Escape) ? null : pressed;
            }

            Thread.Sleep(CheckEvery);
        }

        return null;
    }

    private HashSet<int> KeysDown() =>
        Enumerable.Range(1, HighestKeyCode).Where(code => !MouseButtons.Contains(code) && IsDown(code)).ToHashSet();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int keyCode);
}
