using System.Runtime.InteropServices;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Speech;

namespace FlightGuide;

/// <summary>The first lines of the log file: what this log was made with.</summary>
internal sealed class LogHeader(Func<GuideSettings?> settings, IDataFiles dataFiles)
{
    public IReadOnlyList<string> Lines()
    {
        try
        {
            var files = dataFiles.Read();
            return
            [
                $"----- FlightGuide {AppVersion.Number} ({AppVersion.SourcePage}) on {RuntimeInformation.OSDescription}",
                $"      graphics cards: {ListOf(VulkanGraphicsCards.Names)}",
                $"      guide: {GuideOf(settings() ?? new GuideSettings())}",
                $"      map built: {files.Map.Built ?? "no"}; Wikipedia built: {files.Wikipedia.Built ?? "no"} ({ListOf(files.Wikipedia.Languages)})",
            ];
        }
        catch (Exception problem)
        {
            return [$"----- FlightGuide {AppVersion.Number}; the rest could not be read: {problem.Message}"];       // the log itself must go on
        }
    }

    private static string GuideOf(GuideSettings settings)
    {
        if (!settings.UseAi)
        {
            return $"without generative AI; voice: {settings.Voice}";
        }

        return settings.Ai() is { } ai
            ? $"{ai.Name} ({settings.ModelOf(ai)}); speech recognition: {settings.WhisperModel} on {settings.WhisperDevice}; voice: {settings.Voice}"
            : "Claude Desktop";
    }

    private static string ListOf(IReadOnlyList<string> names) => names.Count > 0 ? string.Join(", ", names) : "none";
}
