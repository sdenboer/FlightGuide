namespace FlightGuide.Core.Domain.Settings;

/// <summary>Windows key codes and the names the page shows for them ("F12", "K", "Numpad 5").</summary>
public static class KeyNames
{
    private const int FirstFunctionKey = 0x70;
    private const int LastFunctionKey = 0x87;
    private const int FirstNumpadKey = 0x60;

    private static readonly Dictionary<int, string> Named = new()
    {
        [0x08] = "Backspace",
        [0x09] = "Tab",
        [0x0D] = "Enter",
        [0x10] = "Shift",
        [0x11] = "Ctrl",
        [0x12] = "Alt",
        [0x13] = "Pause",
        [0x14] = "Caps Lock",
        [0x20] = "Space",
        [0x21] = "Page Up",
        [0x22] = "Page Down",
        [0x23] = "End",
        [0x24] = "Home",
        [0x25] = "Left",
        [0x26] = "Up",
        [0x27] = "Right",
        [0x28] = "Down",
        [0x2D] = "Insert",
        [0x2E] = "Delete",
        [0x90] = "Num Lock",
        [0x91] = "Scroll Lock",
    };

    public static string NameOf(int code)
    {
        if (code is >= FirstFunctionKey and <= LastFunctionKey)
        {
            return $"F{code - FirstFunctionKey + 1}";
        }

        if (code is >= '0' and <= '9' or >= 'A' and <= 'Z')
        {
            return ((char)code).ToString();
        }

        if (code is >= FirstNumpadKey and < FirstNumpadKey + 10)
        {
            return $"Numpad {code - FirstNumpadKey}";
        }

        return Named.GetValueOrDefault(code, $"key {code}");
    }

    /// <summary>The code of a key that <see cref="NameOf"/> names.</summary>
    /// <exception cref="ArgumentException">There is no such key.</exception>
    public static int CodeOf(string name)
    {
        for (var code = 1; code < 255; code++)
        {
            if (string.Equals(NameOf(code), name, StringComparison.OrdinalIgnoreCase))
            {
                return code;
            }
        }

        throw new ArgumentException($"\"{name}\" is not a key FlightGuide knows; set it again on the FlightGuide page");
    }
}
