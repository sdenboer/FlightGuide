namespace FlightGuide.Core.Domain.Settings;

/// <summary>
/// Finds the combination you press, from the keys that are down at every look. Another key than Ctrl, Alt or Shift completes it. Those
/// three can also be chosen by themselves: then letting go completes it.
/// </summary>
/// <param name="alreadyDown">Keys that were down before: they do not count until they are pressed again.</param>
public sealed class KeyCombinationPicker(IEnumerable<int> alreadyDown)
{
    private const int LeftShift = 0xA0;
    private const int RightAlt = 0xA5;

    private readonly HashSet<int> ignored = [.. alreadyDown];
    private IReadOnlyList<int> modifiersHeld = [];

    /// <summary>The combination once it is complete, else null.</summary>
    public KeyCombination? Look(IReadOnlySet<int> down)
    {
        ignored.IntersectWith(down);
        var pressed = down.Where(code => !ignored.Contains(code) && !IsSideOfModifier(code)).Order().ToList();
        var modifiers = pressed.Where(KeyCombination.IsModifier).ToList();
        var others = pressed.Except(modifiers).ToList();
        if (others.Count > 0)
        {
            return KeyCombination.Of([.. modifiers, others[0]]);
        }

        if (modifiersHeld.Except(modifiers).Any())
        {
            return KeyCombination.Of(modifiersHeld);
        }

        modifiersHeld = modifiers;
        return null;
    }

    /// <summary>Windows reports the left and right Shift, Ctrl and Alt too, next to the key itself.</summary>
    private static bool IsSideOfModifier(int code) => code is >= LeftShift and <= RightAlt;
}
