namespace FlightGuide.Core.Domain.Settings;

/// <summary>What the page offers to choose from, for API mode.</summary>
public static class SpeechChoices
{
    public static IReadOnlyDictionary<string, string> Voices { get; } = new Dictionary<string, string>
    {
        ["af_bella"] = "Bella (American, female)",
        ["af_heart"] = "Heart (American, female)",
        ["af_sarah"] = "Sarah (American, female)",
        ["am_adam"] = "Adam (American, male)",
        ["am_michael"] = "Michael (American, male)",
        ["bf_emma"] = "Emma (British, female)",
        ["bf_isabella"] = "Isabella (British, female)",
        ["bm_fable"] = "Fable (British, male)",
        ["bm_george"] = "George (British, male)",
        ["bm_lewis"] = "Lewis (British, male)",
    };

    public static IReadOnlyDictionary<string, string> WhisperModels { get; } = new Dictionary<string, string>
    {
        ["base.en"] = "Small (150 MB)",
        ["small.en"] = "Medium (500 MB)",
        ["large-v3-turbo"] = "Large (1.6 GB)",
    };
}
