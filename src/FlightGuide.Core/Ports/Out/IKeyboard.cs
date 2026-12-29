using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Ports.Out;

/// <summary>The keys, also those of a HOTAS button that spad.next turns into a key.</summary>
public interface IKeyboard
{
    bool IsDown(int keyCode);

    /// <summary>The next key or combination that is pressed (keys already down do not count), or null after the time, or with Escape.</summary>
    KeyCombination? NextKeysPressed(TimeSpan giveUpAfter);
}
