using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Core.Services.App;

/// <summary>The key that keeps the guide quiet: one press stops it, the next lets it talk by itself again. Only when FlightGuide itself talks.</summary>
public sealed class QuietKey(ISettingsStore settings, IKeyboard keyboard, VoiceChat voiceChat)
{
    private string keyInUse = "";
    private bool wasDown;
    private volatile bool isListening;

    /// <summary>Looks at the key. Call about every 20 milliseconds.</summary>
    /// <param name="isPickingAKey">Someone is choosing another key on the page, so this press is not meant for the guide.</param>
    public void Step(bool isPickingAKey)
    {
        var wanted = settings.Current;
        if (wanted.QuietKey.Length == 0 || wanted.QuietKey == wanted.PttKey || !wanted.TalksItself())
        {
            keyInUse = "";
            return;
        }

        var isDown = KeyCombination.Parse(wanted.QuietKey).Codes.All(keyboard.IsDown);
        var isJustChosen = wanted.QuietKey != keyInUse;           // the press that chose it is still going on
        if (isDown && !wasDown && !isJustChosen && !isPickingAKey && !isListening)
        {
            voiceChat.SwitchQuiet();
        }

        (keyInUse, wasDown) = (wanted.QuietKey, isDown);
    }

    /// <summary>Waits for the next key or combination you press, and makes it this key.</summary>
    public KeyAnswer ListenForKey()
    {
        isListening = true;
        try
        {
            if (keyboard.NextKeysPressed(PushToTalk.ListenForKeyFor) is { } keys)
            {
                var talkKey = settings.Current.PttKey;
                if (talkKey.Length > 0 && keys.Overlaps(KeyCombination.Parse(talkKey)))
                {
                    return new KeyAnswer(settings.Current.QuietKey, $"{keys.Name} is too much like Talk ({talkKey})");
                }

                settings.Save(settings.Current with { QuietKey = keys.Name });
            }
        }
        finally
        {
            isListening = false;
        }

        return new KeyAnswer(settings.Current.QuietKey);
    }
}
