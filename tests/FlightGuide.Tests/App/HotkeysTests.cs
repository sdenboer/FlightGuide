using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.App;

/// <summary>Choosing the keys, and what a press is. What the guide does then is in VoiceChatTests.</summary>
public class HotkeysTests
{
    private const int Shift = 0x10;
    private const int F9 = 0x78;
    private const int F10 = 0x79;

    private readonly FakeSettings settings = new() { Current = new GuideSettings { GuideMode = "api", PttKey = "F12", QuietKey = "F9" } };
    private readonly FakeKeyboard keyboard = new();
    private readonly VoiceChat voiceChat;
    private readonly Hotkeys hotkeys;

    public HotkeysTests()
    {
        voiceChat = TestVoiceChat.With(settings);
        hotkeys = new Hotkeys(settings, keyboard, voiceChat);
        hotkeys.Step();
    }

    private bool IsQuiet => voiceChat.State().Voice.IsQuiet;

    private void PressAndLetGo(int key)
    {
        keyboard.Down.Add(key);
        hotkeys.Step();
        hotkeys.Step();                              // held for a while: still one press
        keyboard.Down.Remove(key);
        hotkeys.Step();
    }

    [Fact]
    public void Every_press_switches_it()
    {
        PressAndLetGo(F9);
        Assert.True(IsQuiet);

        PressAndLetGo(F9);
        Assert.False(IsQuiet);
    }

    [Fact]
    public void The_press_that_chooses_the_key_does_not_switch_it()
    {
        keyboard.NextKeys = KeyCombination.Of(F10);
        keyboard.Down.Add(F10);
        Assert.Equal(new KeyAnswer("F10"), hotkeys.ListenForKey(Hotkey.PauseCommentary));
        hotkeys.Step();
        keyboard.Down.Remove(F10);
        hotkeys.Step();
        Assert.False(IsQuiet);

        PressAndLetGo(F10);
        Assert.True(IsQuiet);
    }

    [Fact]
    public void The_push_to_talk_key_is_refused()
    {
        settings.Current = settings.Current with { PttKey = "F10" };
        keyboard.NextKeys = KeyCombination.Of(F10);

        Assert.Equal(new KeyAnswer("F9", "F10 is too much like Push to Talk (F10)"), hotkeys.ListenForKey(Hotkey.PauseCommentary));
        Assert.Equal("F9", settings.Current.QuietKey);
    }

    [Fact]
    public void A_part_of_the_push_to_talk_combination_is_refused()
    {
        settings.Current = settings.Current with { PttKey = "Shift+F10" };
        keyboard.NextKeys = KeyCombination.Of(F10);

        Assert.Equal(new KeyAnswer("F9", "F10 is too much like Push to Talk (Shift+F10)"), hotkeys.ListenForKey(Hotkey.PauseCommentary));
    }

    [Theory]
    [InlineData("", "F12", "api")]
    [InlineData("F9", "F9", "api")]
    [InlineData("F9", "F12", "claude")]
    public void Without_a_key_of_its_own_or_outside_api_mode_nothing_happens(string quiet, string pushToTalk, string mode)
    {
        settings.Current = settings.Current with { QuietKey = quiet, PttKey = pushToTalk, GuideMode = mode };

        PressAndLetGo(F9);

        Assert.False(IsQuiet);
    }

    [Theory]
    [InlineData("api")]
    [InlineData("desktop")]
    public void It_also_works_without_ai(string mode)
    {
        settings.Current = settings.Current with { UseAi = false, GuideMode = mode };

        PressAndLetGo(F9);

        Assert.True(IsQuiet);
    }

    [Fact]
    public void A_press_while_you_choose_another_key_is_not_meant_for_the_guide()
    {
        keyboard.WhileWaiting = () => PressAndLetGo(F9);

        hotkeys.ListenForKey(Hotkey.PushToTalk);

        Assert.False(IsQuiet);
    }

    [Fact]
    public void No_hotkey_has_a_key_until_you_choose_one()
    {
        Assert.All(Hotkey.All, hotkey => Assert.Equal("", hotkey.KeyIn(new GuideSettings())));
    }

    public static TheoryData<string> Labels => new(Hotkey.All.Select(hotkey => hotkey.Label));

    [Theory]
    [MemberData(nameof(Labels))]
    public void Every_hotkey_takes_the_combination_you_press(string label)
    {
        var hotkey = Hotkey.All.Single(other => other.Label == label);
        keyboard.NextKeys = KeyCombination.Of(Shift, F10);

        Assert.Equal(new KeyAnswer("Shift+F10"), hotkeys.ListenForKey(hotkey));
        Assert.Equal("Shift+F10", hotkey.KeyIn(settings.Current));

        keyboard.NextKeys = null;                                  // Escape, or no key in time
        Assert.Equal(new KeyAnswer("Shift+F10"), hotkeys.ListenForKey(hotkey));
    }

    [Fact]
    public void The_key_of_any_other_hotkey_is_refused()
    {
        var surprise = Hotkey.OnDemand[CommentaryType.All[0]];
        settings.Current = surprise.WithKey(settings.Current, "Ctrl+F10");
        keyboard.NextKeys = KeyCombination.Of(F10);

        Assert.All(Hotkey.All.Where(hotkey => hotkey != surprise), hotkey =>
            Assert.Equal(new KeyAnswer(hotkey.KeyIn(settings.Current), "F10 is too much like Surprise Me (Ctrl+F10)"), hotkeys.ListenForKey(hotkey)));
    }

    [Theory]
    [InlineData(true, "desktop", new[] { "Push to Talk" })]
    [InlineData(true, "api", new[] { "Push to Talk", "Pause Commentary", "Surprise Me", "Point Out a Sight", "Tell a Story" })]
    [InlineData(false, "desktop", new[] { "Pause Commentary", "Surprise Me", "Point Out a Sight", "Tell a Story" })]
    public void Only_hotkeys_that_do_something_are_shown(bool useAi, string mode, string[] shown)
    {
        var now = new GuideSettings { UseAi = useAi, GuideMode = mode };

        Assert.Equal(shown, Hotkey.All.Where(hotkey => hotkey.WorksWith(now)).Select(hotkey => hotkey.Label));
    }
}
