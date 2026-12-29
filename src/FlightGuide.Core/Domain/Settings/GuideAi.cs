namespace FlightGuide.Core.Domain.Settings;

/// <summary>An AI the guide can talk through with your own API key.</summary>
/// <param name="Mode">Its value of the guide mode setting.</param>
/// <param name="KeyName">The name its key is stored under.</param>
/// <param name="KeyPage">Where you get a key.</param>
public sealed record GuideAi(string Mode, string Name, string KeyName, string KeyPage, string DefaultModel)
{
    /// <summary>Its mode is just "api", because it was the only AI until December 2026.</summary>
    public static GuideAi Claude { get; } = new("api", "Claude", "CLAUDE_API_KEY", "console.anthropic.com", "claude-haiku-5-5");

    public static GuideAi OpenAi { get; } = new("openai", "OpenAI", "OPENAI_API_KEY", "platform.openai.com", "gpt-6-luna");

    public static GuideAi Gemini { get; } = new("gemini", "Gemini", "GEMINI_API_KEY", "aistudio.google.com", "gemini-3.5-flash-lite");

    public static IReadOnlyList<GuideAi> All { get; } = [Claude, OpenAi, Gemini];
}
