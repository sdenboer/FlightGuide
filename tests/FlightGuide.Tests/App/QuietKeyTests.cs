using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.App;

/// <summary>The key that keeps the guide quiet. What quiet does is in VoiceChatTests.</summary>
public class QuietKeyTests
{
    private const int F9 = 0x78;
    private const int F10 = 0x79;

    private readonly FakeSettings settings = new() { Current = new GuideSettings { GuideMode = "api", PttKey = "F12", QuietKey = "F9" } };
    private readonly FakeKeyboard keyboard = new();
    private readonly VoiceChat voiceChat;
    private readonly QuietKey quietKey;

    public QuietKeyTests()
    {
        voiceChat = TestVoiceChat.With(settings);
        quietKey = new QuietKey(settings, keyboard, voiceChat);
        quietKey.Step(isPickingAKey: false);
    }

    private bool IsQuiet => voiceChat.State().Voice.IsQuiet;

    private void PressAndLetGo(int key, bool isPickingAKey = false)
    {
        keyboard.Down.Add(key);
        quietKey.Step(isPickingAKey);
        quietKey.Step(isPickingAKey);                              // held for a while: still one press
        keyboard.Down.Remove(key);
        quietKey.Step(isPickingAKey);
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
        Assert.Equal(new KeyAnswer("F10"), quietKey.ListenForKey());
        quietKey.Step(isPickingAKey: false);
        keyboard.Down.Remove(F10);
        quietKey.Step(isPickingAKey: false);
        Assert.False(IsQuiet);

        PressAndLetGo(F10);
        Assert.True(IsQuiet);
    }

    [Fact]
    public void The_push_to_talk_key_is_refused()
    {
        settings.Current = settings.Current with { PttKey = "F10" };
        keyboard.NextKeys = KeyCombination.Of(F10);

        Assert.Equal(new KeyAnswer("F9", "F10 is too much like Talk (F10)"), quietKey.ListenForKey());
        Assert.Equal("F9", settings.Current.QuietKey);
    }

    [Fact]
    public void A_part_of_the_push_to_talk_combination_is_refused()
    {
        settings.Current = settings.Current with { PttKey = "Shift+F10" };
        keyboard.NextKeys = KeyCombination.Of(F10);

        Assert.Equal(new KeyAnswer("F9", "F10 is too much like Talk (Shift+F10)"), quietKey.ListenForKey());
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
        PressAndLetGo(F9, isPickingAKey: true);

        Assert.False(IsQuiet);
    }

    [Fact]
    public void There_is_no_quiet_key_until_you_choose_one()
    {
        Assert.Equal("", new GuideSettings().QuietKey);
    }
}
