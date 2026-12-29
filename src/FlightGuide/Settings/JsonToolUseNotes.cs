using System.Text.Json;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Settings;

/// <summary>tools_seen.json: when Claude Desktop last started and last used the tools.</summary>
internal sealed class JsonToolUseNotes(string path) : IDesktopToolUse
{
    public void NoteStarted() => Remember("started");

    public void NoteUsed() => Remember("used");

    public ToolUseTimes Seen()
    {
        var seen = Read();
        return new ToolUseTimes(seen.GetValueOrDefault("started"), seen.GetValueOrDefault("used"));
    }

    private void Remember(string what)
    {
        try
        {
            var seen = Read();
            seen[what] = DateTime.Now.ToString("dd MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(seen));
        }
        catch (IOException)
        {
            // Only the setup check uses this: not worth stopping a tool for.
        }
    }

    private Dictionary<string, string> Read()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? [] : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
