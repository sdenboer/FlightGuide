using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Core.Services.Settings;

namespace FlightGuide.Tests.Fakes;

/// <summary>A voice chat with nothing real behind it, for tests of what is around it.</summary>
internal static class TestVoiceChat
{
    public static VoiceChat With(FakeSettings settings)
    {
        var (secrets, guide, voice, clock) = (new FakeSecretStore(), new FakeTourGuide(), new FakeVoice(), new FakeClock());
        var log = new ActivityLog(clock, new ListLogWriter());
        var toolbox = new ApiTools(new FakeLookAndFind(), new NoSearch(), secrets, guide, new SettingsEditor(settings, secrets, FakeModelCatalog.NoChoices));
        var conversation = new ChatTurn(new FakeClaude().AsChatModels(), secrets, toolbox, guide, voice, settings, new FakeInstructions(), log, clock);
        return new VoiceChat(
            settings, secrets, guide, conversation, new ArticleReader(conversation, guide, voice), new FakeEars(), voice, new FakeRecorder(), new VoiceChatStatus(), log, clock);
    }
}
