using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Core.Services.App;

/// <summary>
/// Push-to-talk for Claude Desktop's voice mode: holding the key opens the microphone, letting go mutes it again.
/// In API mode the key records for the guide instead (the microphone stays as it is). Without generative AI the key does nothing.
/// Follows the key and microphone set on the page straight away, and a new Windows default microphone when that is the choice.
/// </summary>
public sealed class PushToTalk(
    ISettingsStore settings, IKeyboard keyboard, IMicrophones microphones, IBeeper beeper, IListenKey listenKey, ActivityLog log, IClock clock)
{
    private const int OpenBeepHertz = 1200;
    private const int CloseBeepHertz = 800;
    private const double FullVolume = 1.0;
    private const double ProbablyLeftAtZeroByACrash = 0.05;
    private const string GuideApiModeName = "Tour guide (API mode)";

    private static readonly TimeSpan CheckMuteEvery = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan CheckSettingsEvery = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan ListenForKeyFor = TimeSpan.FromSeconds(10);

    /// <summary>The panel can be gone before it lets go: the microphone never stays open longer than this.</summary>
    private static readonly TimeSpan LongestPressOnThePanel = TimeSpan.FromMinutes(1);

    private readonly Lock gate = new();
    private PushToTalkState state = new(null, false, "", null, false);
    private IMicrophone? mic;
    private double volumeWhenOpen = FullVolume;
    private string keyInUse = "";
    private string micChoiceInUse = "";
    private bool isOpen;
    private bool isForGuide;
    private DateTimeOffset lastMuteCheck;
    private DateTimeOffset lastSettingsCheck;
    private DateTimeOffset heldOnThePanelUntil;

    public PushToTalkState State
    {
        get
        {
            lock (gate)
            {
                return state;
            }
        }
    }

    /// <summary>Looks at the key and the microphone. Call about every 20 milliseconds.</summary>
    public void Step()
    {
        lock (gate)
        {
            var wanted = settings.Current;
            try
            {
                FollowTheSettings(wanted);
            }
            catch (Exception problem) when (IsAboutTheMicrophone(problem))
            {
                // The headset was switched off, for example.
                mic = null;
                Report(null, wanted.PttKey, $"push-to-talk stopped: {problem.Message}");
                log.Failure("Push-to-talk", problem);
            }
        }
    }

    /// <summary>The microphone button of the toolbar panel: the same as holding the key, or letting go of it.</summary>
    public void HoldOnThePanel(bool isHeld)
    {
        lock (gate)
        {
            heldOnThePanelUntil = isHeld ? clock.Now + LongestPressOnThePanel : DateTimeOffset.MinValue;
        }
    }

    /// <summary>Gives the microphone back, unmuted. Safe to call twice.</summary>
    public void Stop()
    {
        lock (gate)
        {
            LetGo();
            GiveBackTheMic();
        }
    }

    public IReadOnlyList<string> Microphones() => microphones.Names().Order().ToList();

    /// <summary>The Windows default microphone, if there is one.</summary>
    public string? DefaultMicrophone() => microphones.Names().FirstOrDefault();

    /// <summary>Waits for the next key or combination you press, and makes it the push-to-talk key.</summary>
    public KeyAnswer ListenForKey()
    {
        SetListening(true);
        try
        {
            if (keyboard.NextKeysPressed(ListenForKeyFor) is { } keys)
            {
                var quietKey = settings.Current.QuietKey;
                if (quietKey.Length > 0 && keys.Overlaps(KeyCombination.Parse(quietKey)))
                {
                    return new KeyAnswer(settings.Current.PttKey, $"{keys.Name} is too much like Mute ({quietKey})");
                }

                settings.Save(settings.Current with { PttKey = keys.Name });
            }
        }
        finally
        {
            SetListening(false);
        }

        return new KeyAnswer(settings.Current.PttKey);
    }

    private void FollowTheSettings(GuideSettings wanted)
    {
        if (!wanted.UseAi)
        {
            LetGo();
            GiveBackTheMic();
            Report(null, "", null);
            return;
        }

        if (wanted.PttKey.Length == 0)
        {
            LetGo();
            GiveBackTheMic();
            Report(null, "", "No talk key");
            return;
        }

        if (wanted.AnswersThroughApi())
        {
            FollowTheKeyForGuide(wanted);
            return;
        }

        if (isForGuide)
        {
            LetGo();                               // back from API mode: the mic is looked for again
            GiveBackTheMic();
        }

        if (mic is null ? IsTimeToLookForAMic() : SettingsChanged(wanted))
        {
            SelectTheMic(wanted);
        }

        if (mic is not null)
        {
            FollowTheKey(wanted);
        }
    }

    private bool IsTimeToLookForAMic()
    {
        var now = clock.Now;
        if (now - lastSettingsCheck < CheckSettingsEvery)
        {
            return false;
        }

        lastSettingsCheck = now;
        return true;
    }

    private bool SettingsChanged(GuideSettings wanted)
    {
        if (wanted.PttKey != keyInUse || wanted.MicName != micChoiceInUse)
        {
            return true;
        }

        var now = clock.Now;
        if (isOpen || now - lastSettingsCheck < CheckSettingsEvery)
        {
            return false;
        }

        lastSettingsCheck = now;
        var current = microphones.Find(micChoiceInUse);
        return current is null || !current.IsSameAs(mic!);
    }

    private void SelectTheMic(GuideSettings wanted)
    {
        GiveBackTheMic();
        mic = microphones.Find(wanted.MicName);
        if (mic is null)
        {
            Report(null, wanted.PttKey, "no microphone connected");
            return;
        }

        keyInUse = wanted.PttKey;
        micChoiceInUse = wanted.MicName;
        volumeWhenOpen = mic.Volume < ProbablyLeftAtZeroByACrash ? FullVolume : mic.Volume;
        mic.Silence(true, volumeWhenOpen);
        Report(mic.Name, keyInUse, null);
        log.Write($"Push-to-talk: hold {keyInUse} to talk. Mic: {mic.Name} at {volumeWhenOpen:P0} (muted until then)");
    }

    private void FollowTheKey(GuideSettings wanted)
    {
        var isHeld = IsKeyHeld();
        if (isHeld && !isOpen)
        {
            isOpen = true;
            Beep(wanted, OpenBeepHertz);
            mic!.Silence(false, volumeWhenOpen);
        }
        else if (!isHeld && isOpen)
        {
            isOpen = false;
            mic!.Silence(true, volumeWhenOpen);
            Beep(wanted, CloseBeepHertz);
        }
        else if (!isHeld && clock.Now - lastMuteCheck >= CheckMuteEvery)
        {
            lastMuteCheck = clock.Now;
            if (!mic!.IsSilent)
            {
                mic.Silence(true, volumeWhenOpen);          // something else turned the mic back on
            }
        }

        state = state with { Live = isOpen };
    }

    /// <summary>API mode: the key records for the guide, while the guide is listening. The microphone is left alone.</summary>
    private void FollowTheKeyForGuide(GuideSettings wanted)
    {
        if (!isForGuide || keyInUse != wanted.PttKey)
        {
            LetGo();
            GiveBackTheMic();
            isForGuide = true;
            keyInUse = wanted.PttKey;
            Report(GuideApiModeName, keyInUse, null);
        }

        var isHeld = listenKey.IsListening() && IsKeyHeld();
        if (isHeld && !isOpen)
        {
            isOpen = true;
            Beep(wanted, OpenBeepHertz);
            StartRecording();
        }
        else if (!isHeld && isOpen)
        {
            LetGo();
            Beep(wanted, CloseBeepHertz);
        }

        state = state with { Live = isOpen };
    }

    private bool IsKeyHeld() => KeyCombination.Parse(keyInUse).Codes.All(keyboard.IsDown) || clock.Now < heldOnThePanelUntil;

    /// <summary>Without a microphone that works the page says so, and the next press tries again.</summary>
    private void StartRecording()
    {
        try
        {
            listenKey.Press();
            Report(GuideApiModeName, keyInUse, null);
        }
        catch (Exception problem) when (IsAboutTheMicrophone(problem))
        {
            Report(GuideApiModeName, keyInUse, $"the microphone could not start: {problem.Message}");
            log.Failure("Starting the microphone", problem);
        }
    }

    /// <summary>What Windows says no with: no access when the privacy settings keep apps from the microphone, the others when it is gone or strange.</summary>
    private static bool IsAboutTheMicrophone(Exception problem) =>
        problem is InvalidOperationException or NotSupportedException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException;

    /// <summary>If the guide was recording, hand the recording over.</summary>
    private void LetGo()
    {
        if (isForGuide && isOpen)
        {
            listenKey.Release();
        }

        isOpen = false;
    }

    private void Beep(GuideSettings wanted, int hertz)
    {
        if (wanted.PttBeeps)
        {
            beeper.Beep(hertz);
        }
    }

    private void GiveBackTheMic()
    {
        mic?.Silence(false, volumeWhenOpen);
        mic = null;
        isOpen = false;
        isForGuide = false;
        keyInUse = "";
        micChoiceInUse = "";
    }

    private void Report(string? micName, string key, string? problem)
    {
        if (problem is not null && problem != state.Problem)
        {
            log.Write(problem);
        }

        state = state with { Mic = micName, Key = key, Problem = problem, Live = false };
    }

    private void SetListening(bool listening)
    {
        lock (gate)
        {
            state = state with { Listening = listening };
        }
    }
}

/// <summary>What the page shows: which mic, whether it is open, and any problem.</summary>
public sealed record PushToTalkState(string? Mic, bool Live, string Key, string? Problem, bool Listening);
