using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Loop;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.App;

public class PushToTalkLoopTests
{
    private readonly FakeSettings settings = new() { Current = new GuideSettings { PttKey = "F12" } };
    private readonly FakeKeyboard keyboard = new();
    private readonly FakeMicrophones microphones = new();
    private readonly FakeMicrophone mic = new("Headset");
    private readonly ListLogWriter logLines = new();
    private readonly PushToTalkLoop loop;

    public PushToTalkLoopTests()
    {
        microphones.Connected.Add(mic);
        var log = new ActivityLog(new FakeClock(), logLines);
        var pushToTalk = new PushToTalk(settings, keyboard, microphones, new FakeBeeper(), new FakeListenKey(), log, new FakeClock());
        loop = new PushToTalkLoop(pushToTalk, new Hotkeys(settings, keyboard, TestVoiceChat.With(settings)), log);
    }

    [Fact]
    public async Task An_unexpected_error_gives_the_microphone_back()
    {
        keyboard.Problem = new InvalidCastException("wrong thread");

        using var stop = new CancellationTokenSource();

        var running = loop.RunAsync(stop.Token);
        Assert.True(SpinWait.SpinUntil(() => logLines.Failures.Count > 0, TimeSpan.FromSeconds(10)));

        Assert.False(mic.IsSilent);
        Assert.True(mic.WasSilenced);
        Assert.False(running.IsCompleted);
        await stop.CancelAsync();
        await running;
    }
}
