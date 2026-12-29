namespace FlightGuide.Core.Domain.Settings;

/// <summary>One key, or keys you hold together: "F12", "Ctrl+Alt+Shift+F12".</summary>
public sealed class KeyCombination
{
    private const char Separator = '+';
    private const int Shift = 0x10;
    private const int Ctrl = 0x11;
    private const int Alt = 0x12;

    /// <summary>In the order in which Windows names them.</summary>
    private static readonly int[] Modifiers = [Ctrl, Alt, Shift];

    private KeyCombination(IEnumerable<int> codes)
    {
        var distinct = codes.Distinct().ToList();
        Codes = [.. Modifiers.Where(distinct.Contains), .. distinct.Where(code => !IsModifier(code)).Order()];
    }

    /// <summary>The Windows key codes, the modifiers first.</summary>
    public IReadOnlyList<int> Codes { get; }

    public string Name => string.Join(Separator, Codes.Select(KeyNames.NameOf));

    public static bool IsModifier(int code) => Modifiers.Contains(code);

    public static KeyCombination Of(params IEnumerable<int> codes) => new(codes);

    /// <summary>The keys that <see cref="Name"/> names.</summary>
    /// <exception cref="ArgumentException">There is no such key.</exception>
    public static KeyCombination Parse(string name) =>
        new(name.Split(Separator, StringSplitOptions.TrimEntries).Select(KeyNames.CodeOf));

    /// <summary>Whether holding one of the two also holds the other: "F12" and "Shift+F12" cannot be told apart.</summary>
    public bool Overlaps(KeyCombination other) => Codes.All(other.Codes.Contains) || other.Codes.All(Codes.Contains);
}
