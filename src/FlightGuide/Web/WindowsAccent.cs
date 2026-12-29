using Microsoft.Win32;

namespace FlightGuide.Web;

/// <summary>Your Windows accent colour as "#0067c0", in the darker shade Windows itself uses on light. Fluent makes the other shades from it.</summary>
internal static class WindowsAccent
{
    /// <summary>Null when Windows does not say; the page then keeps the standard blue.</summary>
    public static string? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent");
        return Shade(key?.GetValue("AccentPalette") as byte[]);
    }

    /// <summary>The palette is eight colours of four bytes (red, green, blue, -): light 3 to 1, the accent, dark 1 to 3 and one more.</summary>
    public static string? Shade(byte[]? palette) =>
        palette is { Length: >= 20 } ? Hex(palette, 4) : null;

    private static string Hex(byte[] palette, int colour) =>
        $"#{palette[colour * 4]:x2}{palette[colour * 4 + 1]:x2}{palette[colour * 4 + 2]:x2}";
}
