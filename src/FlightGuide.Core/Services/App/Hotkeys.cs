using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Core.Services.App;

/// <summary>
/// Your hotkeys: choosing the key of each, and doing what the ones for commentary are for. Holding one down is one press.
/// The push-to-talk key works while you hold it, so <see cref="PushToTalk"/> follows that one.
/// </summary>
public sealed class Hotkeys(ISettingsStore settings, IKeyboard keyboard, VoiceChat voiceChat)
{
    private static readonly TimeSpan ListenForKeyFor = TimeSpan.FromSeconds(10);

    private readonly IReadOnlyList<PressedKey> pressedKeys =
    [
        new(Hotkey.PauseCommentary, voiceChat.SwitchQuiet),
        .. Hotkey.OnDemand.Select(entry => new PressedKey(entry.Value, () => voiceChat.TellNow(entry.Key))),
    ];

    private volatile bool isListening;

    /// <summary>Looks at the keys. Call about every 20 milliseconds.</summary>
    public void Step()
    {
        var now = settings.Current;
        foreach (var pressed in pressedKeys)
        {
            Follow(pressed, now);
        }
    }

    private void Follow(PressedKey pressed, GuideSettings now)
    {
        var key = pressed.Hotkey.KeyIn(now);
        if (key.Length == 0 || !pressed.Hotkey.WorksWith(now) || IsOfAnEarlierHotkey(pressed.Hotkey, key, now))
        {
            pressed.KeyInUse = "";
            return;
        }

        var isDown = KeyCombination.Parse(key).Codes.All(keyboard.IsDown);
        var isJustChosen = key != pressed.KeyInUse;               // the press that chose it is still going on
        if (isDown && !pressed.WasDown && !isJustChosen && !isListening)
        {
            pressed.Do();
        }

        (pressed.KeyInUse, pressed.WasDown) = (key, isDown);
    }

    /// <summary>The page refuses the same key twice, but you can still write it in the settings file: then only the first one works.</summary>
    private static bool IsOfAnEarlierHotkey(Hotkey hotkey, string key, GuideSettings now) =>
        Hotkey.All.TakeWhile(other => other != hotkey).Any(other => other.KeyIn(now) == key);

    /// <summary>Waits for the next key or combination you press, and makes it the key of this hotkey, unless it is too much like another one.</summary>
    public KeyAnswer ListenForKey(Hotkey hotkey)
    {
        isListening = true;
        try
        {
            if (keyboard.NextKeysPressed(ListenForKeyFor) is { } keys)
            {
                var now = settings.Current;
                if (Hotkey.All.FirstOrDefault(other => other != hotkey && IsTooMuchLike(keys, other.KeyIn(now))) is { } taken)
                {
                    return new KeyAnswer(hotkey.KeyIn(now), $"{keys.Name} is too much like {taken.Label} ({taken.KeyIn(now)})");
                }

                settings.Save(hotkey.WithKey(now, keys.Name));
            }
        }
        finally
        {
            isListening = false;
        }

        return new KeyAnswer(hotkey.KeyIn(settings.Current));
    }

    private static bool IsTooMuchLike(KeyCombination keys, string other) => other.Length > 0 && keys.Overlaps(KeyCombination.Parse(other));

    /// <summary>A hotkey that does something once at every press.</summary>
    private sealed class PressedKey(Hotkey hotkey, Action action)
    {
        public Hotkey Hotkey => hotkey;

        public string KeyInUse { get; set; } = "";

        public bool WasDown { get; set; }

        public void Do() => action();
    }
}
