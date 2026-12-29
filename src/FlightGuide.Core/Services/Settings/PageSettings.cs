using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Settings;

/// <summary>The settings as the page shows them.</summary>
public sealed record PageSettings(
    GuideSettings Settings,
    string ClaudeApiKeyEnd,
    string OpenAiApiKeyEnd,
    string GeminiApiKeyEnd,
    string SerperApiKeyEnd,
    IReadOnlyDictionary<GuideAi, IReadOnlyList<ModelOption>> Models);
