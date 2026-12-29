using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.App;

public class PushToTalkTests
{
    private const int F12 = 0x7B;
    private const int K = 0x4B;
    private const int Shift = 0x10;
    private const int Ctrl = 0x11;
    private const int AccessDenied = unchecked((int)0x80070005);

    private readonly FakeSettings settings = new() { Current = new GuideSettings { PttKey = "F12" } };
    private readonly FakeKeyboard keyboard = new();
    private readonly FakeMicrophones microphones = new();
    private readonly FakeBeeper beeper = new();
    private readonly FakeListenKey listenKey = new();
    private readonly ListLogWriter logLines = new();
    private readonly FakeClock clock = new();
    private readonly FakeMicrophone mic = new("Headset");
    private readonly PushToTalk pushToTalk;

    public PushToTalkTests()
    {
        microphones.Connected.Add(mic);
        pushToTalk = new PushToTalk(settings, keyboard, microphones, beeper, listenKey, new ActivityLog(clock, logLines), clock);
    }

    [Fact]
    public void The_mic_is_muted_until_the_key_is_held()
    {
        pushToTalk.Step();

        Assert.True(mic.IsSilent);
        Assert.Equal(new PushToTalkState("Headset", false, "F12", null, false), pushToTalk.State);
        Assert.Contains("hold F12 to talk. Mic: Headset at 100% (muted until then)", logLines.Lines.Single());
    }

    [Fact]
    public void Holding_the_key_opens_the_mic_with_a_high_beep_and_letting_go_closes_it_with_a_low_one()
    {
        pushToTalk.Step();

        keyboard.Down.Add(F12);
        pushToTalk.Step();
        var whileHeld = (mic.IsSilent, pushToTalk.State.Live);
        keyboard.Down.Clear();
        pushToTalk.Step();

        Assert.Equal((false, true), whileHeld);
        Assert.True(mic.IsSilent);
        Assert.False(pushToTalk.State.Live);
        Assert.Equal([1200, 800], beeper.Beeps);
    }

    [Theory]
    [InlineData("", "desktop", "No talk key")]
    [InlineData("F12", "api", null)]
    public void A_headset_that_is_switched_off_does_not_stop_a_change_of_the_settings(string key, string mode, string? problemAfterwards)
    {
        pushToTalk.Step();
        mic.Problem = new System.Runtime.InteropServices.COMException("no headset");
        settings.Current = settings.Current with { PttKey = key, GuideMode = mode };

        pushToTalk.Step();
        Assert.Equal("push-to-talk stopped: no headset", pushToTalk.State.Problem);
        pushToTalk.Step();

        Assert.Equal(problemAfterwards, pushToTalk.State.Problem);
    }

    [Fact]
    public void Switching_ai_off_gives_the_muted_mic_back_and_the_key_does_nothing()
    {
        pushToTalk.Step();
        Assert.True(mic.IsSilent);

        settings.Current = settings.Current with { UseAi = false };
        pushToTalk.Step();
        keyboard.Down.Add(F12);
        pushToTalk.HoldOnThePanel(true);
        pushToTalk.Step();

        Assert.Equal((false, 1.0), (mic.IsSilent, mic.Volume));
        Assert.Equal(new PushToTalkState(null, false, "", null, false), pushToTalk.State);
        Assert.Empty(beeper.Beeps);
        Assert.Equal(0, listenKey.Presses);
    }

    [Theory]
    [InlineData("api")]
    [InlineData("desktop")]
    public void Without_ai_the_mic_is_never_touched(string mode)
    {
        settings.Current = settings.Current with { UseAi = false, GuideMode = mode };
        keyboard.Down.Add(F12);

        pushToTalk.Step();

        Assert.False(mic.WasSilenced);
        Assert.Equal(0, listenKey.Presses);
    }

    [Fact]
    public void Switching_ai_off_while_you_talk_ends_the_recording()
    {
        settings.Current = settings.Current with { GuideMode = "api" };
        keyboard.Down.Add(F12);
        pushToTalk.Step();
        Assert.True(pushToTalk.State.Live);

        settings.Current = settings.Current with { UseAi = false };
        pushToTalk.Step();

        Assert.Equal(1, listenKey.Releases);
        Assert.False(pushToTalk.State.Live);
    }

    [Fact]
    public void The_button_on_the_panel_opens_the_mic_until_it_lets_go()
    {
        pushToTalk.Step();

        pushToTalk.HoldOnThePanel(true);
        pushToTalk.Step();
        var whileHeld = mic.IsSilent;
        pushToTalk.HoldOnThePanel(false);
        pushToTalk.Step();

        Assert.False(whileHeld);
        Assert.True(mic.IsSilent);
    }

    [Fact]
    public void A_panel_that_never_lets_go_loses_the_mic_after_a_minute()
    {
        pushToTalk.Step();
        pushToTalk.HoldOnThePanel(true);
        pushToTalk.Step();

        clock.Advance(seconds: 60);
        pushToTalk.Step();

        Assert.True(mic.IsSilent);
    }

    [Fact]
    public void No_beeps_when_they_are_switched_off()
    {
        settings.Current = settings.Current with { PttBeeps = false };
        pushToTalk.Step();

        keyboard.Down.Add(F12);
        pushToTalk.Step();

        Assert.Empty(beeper.Beeps);
    }

    [Fact]
    public void The_volume_comes_back_to_what_it_was()
    {
        mic.Silence(false, 0.6);
        pushToTalk.Step();

        keyboard.Down.Add(F12);
        pushToTalk.Step();

        Assert.Equal(0.6, mic.Volume);
    }

    [Fact]
    public void A_mic_left_at_zero_by_a_crash_opens_at_full_volume()
    {
        mic.Silence(true, 0.6);
        pushToTalk.Step();

        keyboard.Down.Add(F12);
        pushToTalk.Step();

        Assert.Equal(1.0, mic.Volume);
    }

    [Fact]
    public void A_mic_that_something_else_unmuted_is_muted_again_within_a_moment()
    {
        pushToTalk.Step();
        mic.Silence(false, 1.0);

        clock.Advance(1);
        pushToTalk.Step();

        Assert.True(mic.IsSilent);
    }

    [Fact]
    public void No_key_set_means_push_to_talk_is_off_and_the_mic_is_left_alone()
    {
        settings.Current = settings.Current with { PttKey = "" };

        pushToTalk.Step();

        Assert.False(mic.IsSilent);
        Assert.Equal("No talk key", pushToTalk.State.Problem);
    }

    [Fact]
    public void Without_a_microphone_it_says_so_once()
    {
        microphones.Connected.Clear();

        pushToTalk.Step();
        clock.Advance(3);
        pushToTalk.Step();

        Assert.Equal("no microphone connected", pushToTalk.State.Problem);
        Assert.Single(logLines.Lines);
    }

    [Fact]
    public void Another_key_on_the_page_works_straight_away()
    {
        pushToTalk.Step();

        settings.Current = settings.Current with { PttKey = "F9" };
        pushToTalk.Step();
        keyboard.Down.Add(0x78);
        pushToTalk.Step();

        Assert.True(pushToTalk.State.Live);
        Assert.Equal("F9", pushToTalk.State.Key);
    }

    [Fact]
    public void A_combination_opens_the_mic_only_while_all_its_keys_are_held()
    {
        settings.Current = settings.Current with { PttKey = "Ctrl+Shift+F12" };
        pushToTalk.Step();

        keyboard.Down.UnionWith([Shift, F12]);
        pushToTalk.Step();
        Assert.False(pushToTalk.State.Live);

        keyboard.Down.Add(Ctrl);
        pushToTalk.Step();
        Assert.True(pushToTalk.State.Live);

        keyboard.Down.Remove(Shift);
        pushToTalk.Step();
        Assert.False(pushToTalk.State.Live);
    }

    [Fact]
    public void Another_microphone_on_the_page_works_straight_away()
    {
        var other = new FakeMicrophone("Desk mic");
        microphones.Connected.Add(other);
        pushToTalk.Step();

        settings.Current = settings.Current with { MicName = "Desk" };
        pushToTalk.Step();

        Assert.False(mic.IsSilent);
        Assert.True(other.IsSilent);
        Assert.Equal("Desk mic", pushToTalk.State.Mic);
    }

    [Fact]
    public void Stopping_gives_the_mic_back()
    {
        pushToTalk.Step();

        pushToTalk.Stop();
        pushToTalk.Stop();

        Assert.False(mic.IsSilent);
    }

    [Fact]
    public void Set_key_takes_the_next_key_pressed()
    {
        keyboard.NextKeys = KeyCombination.Of(K);

        var key = pushToTalk.ListenForKey().Key;

        Assert.Equal("K", key);
        Assert.Equal("K", settings.Current.PttKey);
        Assert.False(pushToTalk.State.Listening);
    }

    [Fact]
    public void Set_key_takes_a_combination()
    {
        keyboard.NextKeys = KeyCombination.Of(Shift, F12);

        Assert.Equal(new KeyAnswer("Shift+F12"), pushToTalk.ListenForKey());
        Assert.Equal("Shift+F12", settings.Current.PttKey);
    }

    [Fact]
    public void Escape_or_no_key_in_time_keeps_the_old_key()
    {
        keyboard.NextKeys = null;

        Assert.Equal("F12", pushToTalk.ListenForKey().Key);
    }

    [Fact]
    public void The_quiet_key_is_refused()
    {
        settings.Current = settings.Current with { QuietKey = "K" };
        keyboard.NextKeys = KeyCombination.Of(K);

        Assert.Equal(new KeyAnswer("F12", "K is too much like Mute (K)"), pushToTalk.ListenForKey());
        Assert.Equal("F12", settings.Current.PttKey);
    }

    [Fact]
    public void The_microphones_are_listed_for_the_page()
    {
        microphones.Connected.Add(new FakeMicrophone("Analogue"));

        Assert.Equal(["Analogue", "Headset"], pushToTalk.Microphones());
        Assert.Equal("Headset", pushToTalk.DefaultMicrophone());
    }

    [Fact]
    public void In_api_mode_the_key_records_for_the_guide_and_the_microphone_is_left_alone()
    {
        settings.Current = settings.Current with { GuideMode = "api" };
        pushToTalk.Step();

        keyboard.Down.Add(F12);
        pushToTalk.Step();
        var whileHeld = (listenKey.Presses, pushToTalk.State.Live);
        keyboard.Down.Clear();
        pushToTalk.Step();

        Assert.Equal((1, true), whileHeld);
        Assert.Equal(1, listenKey.Releases);
        Assert.False(mic.IsSilent);
        Assert.Equal([1200, 800], beeper.Beeps);
        Assert.Equal("Tour guide (API mode)", pushToTalk.State.Mic);
    }

    [Fact]
    public void In_api_mode_a_microphone_that_cannot_start_is_reported_and_the_next_press_works_again()
    {
        settings.Current = settings.Current with { GuideMode = "api" };
        listenKey.Problem = new System.Runtime.InteropServices.COMException("no microphone");
        keyboard.Down.Add(F12);
        pushToTalk.Step();
        Assert.Equal("the microphone could not start: no microphone", pushToTalk.State.Problem);

        keyboard.Down.Clear();
        pushToTalk.Step();
        listenKey.Problem = null;
        keyboard.Down.Add(F12);
        pushToTalk.Step();

        Assert.Equal(1, listenKey.Presses);
        Assert.Null(pushToTalk.State.Problem);
    }

    [Fact]
    public void In_api_mode_the_key_does_nothing_while_the_guide_is_not_listening()
    {
        settings.Current = settings.Current with { GuideMode = "api" };
        listenKey.Listening = false;
        pushToTalk.Step();

        keyboard.Down.Add(F12);
        pushToTalk.Step();

        Assert.Equal(0, listenKey.Presses);
        Assert.Empty(beeper.Beeps);
    }

    [Fact]
    public void When_the_guide_stops_listening_while_the_key_is_held_the_recording_is_handed_over()
    {
        settings.Current = settings.Current with { GuideMode = "api" };
        pushToTalk.Step();
        keyboard.Down.Add(F12);
        pushToTalk.Step();

        listenKey.Listening = false;
        pushToTalk.Step();

        Assert.Equal(1, listenKey.Releases);
        Assert.False(pushToTalk.State.Live);
    }

    [Fact]
    public void Back_to_claude_desktop_mode_the_microphone_is_muted_again()
    {
        settings.Current = settings.Current with { GuideMode = "api" };
        pushToTalk.Step();
        Assert.False(mic.IsSilent);

        settings.Current = settings.Current with { GuideMode = "desktop" };
        clock.Advance(3);
        pushToTalk.Step();

        Assert.True(mic.IsSilent);
        Assert.Equal("Headset", pushToTalk.State.Mic);
    }

    /// <summary>Windows, Settings, Privacy: "Let desktop apps access your microphone" is off. .NET makes another kind of error of that one.</summary>
    [Theory]
    [InlineData("api")]
    [InlineData("desktop")]
    public void A_microphone_that_windows_does_not_allow_is_reported_and_works_once_it_is_allowed(string mode)
    {
        settings.Current = settings.Current with { GuideMode = mode };
        var notAllowed = System.Runtime.InteropServices.Marshal.GetExceptionForHR(AccessDenied);
        (listenKey.Problem, mic.Problem) = (notAllowed, notAllowed);
        keyboard.Down.Add(F12);
        pushToTalk.Step();
        Assert.NotNull(pushToTalk.State.Problem);

        (listenKey.Problem, mic.Problem) = (null, null);
        keyboard.Down.Clear();
        clock.Advance(5);
        pushToTalk.Step();
        keyboard.Down.Add(F12);
        pushToTalk.Step();

        Assert.True(pushToTalk.State.Live);
        Assert.Null(pushToTalk.State.Problem);
    }
}
