using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Web.Pages;

/// <summary>The line on the Flight page that says whether you can talk to the guide now.</summary>
internal static class TalkLine
{
    public static string Of(PushToTalkState key, bool isApiMode, VoiceChatState guide)
    {
        if (key.Listening)
        {
            return "Press a key";
        }

        if (key.Key.Length == 0)
        {
            return "No talk key";
        }

        if (isApiMode && !guide.Status.IsReadyOrThinking)
        {
            return guide.Status.Text;
        }

        if (key.Problem is not null)
        {
            return key.Problem;
        }

        if (key.Live)
        {
            return isApiMode ? "Listening" : "Talking";
        }

        if (!isApiMode && key.Mic is null)
        {
            return "Starting";
        }

        if (guide.Problem is not null)
        {
            return guide.Problem;
        }

        return guide.Voice.IsQuiet ? "Muted" : "Push to talk";
    }

    /// <summary>Then there is nobody to talk to: the line says how the guide is.</summary>
    public static string WithoutAi(VoiceChatState guide)
    {
        if (!guide.Status.IsReadyOrThinking)
        {
            return guide.Status.Text;
        }

        if (guide.Problem is not null)
        {
            return guide.Problem;
        }

        return guide.Voice.IsQuiet ? "Muted" : "Ready";
    }
}
