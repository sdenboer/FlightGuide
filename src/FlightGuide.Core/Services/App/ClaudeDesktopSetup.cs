using System.Text.Json;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Core.Services.App;

/// <summary>
/// Claude Desktop's project instructions are one line that has it call the flightguide tool (<see cref="ToolTexts.DesktopLine"/>); that
/// tool gives the guide's whole instructions, which are the template without the lines that are only for API mode.
/// The entry starts the small tools program (FlightGuide.ClaudeTools.exe), not the app.
/// </summary>
public sealed class ClaudeDesktopSetup(IInstructions instructions, string executablePath, Func<string>? pilotName = null)
{
    private const string EntryName = "FlightGuide";

    /// <summary>The guide's whole instructions for Claude Desktop: what the flightguide tool gives.</summary>
    public string FullInstructions() => InstructionText.ForClaudeDesktop(instructions.Template(), pilotName?.Invoke() ?? "");

    /// <summary>The text for Claude Desktop's settings (Developer, Edit Config) that adds the FlightGuide tools.</summary>
    public string SettingsEntry()
    {
        var entry = new { mcpServers = new Dictionary<string, object> { [EntryName] = new { command = executablePath } } };
        return JsonSerializer.Serialize(entry, new JsonSerializerOptions { WriteIndented = true });
    }
}
