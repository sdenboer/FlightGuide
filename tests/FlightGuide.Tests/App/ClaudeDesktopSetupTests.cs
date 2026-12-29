using System.Text.Json;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.App;

public class ClaudeDesktopSetupTests
{
    private const string Template = "Always.\n[desktop] Only for Claude Desktop.\n[api] Only for the API.\nAlso always.\n";

    private sealed class FakeInstructions : IInstructions
    {
        public string Template() => ClaudeDesktopSetupTests.Template;

        public string ForSelectedPlace() => throw new NotSupportedException();
    }

    private readonly FakeInstructions instructions = new();

    [Fact]
    public void The_instructions_for_claude_desktop_keep_its_lines_and_drop_those_for_the_api()
    {
        var setup = new ClaudeDesktopSetup(instructions, "C:\\FlightGuide.exe");

        Assert.Equal("Always.\nOnly for Claude Desktop.\nAlso always.\n", setup.FullInstructions());
    }

    [Fact]
    public void What_you_paste_into_claude_desktop_is_one_line_that_calls_the_flightguide_tool()
    {
        Assert.DoesNotContain('\n', ToolTexts.DesktopLine);
        Assert.Contains("flightguide tool", ToolTexts.DesktopLine);
    }

    [Fact]
    public void The_settings_entry_starts_the_tools_program_under_its_own_name()
    {
        var entry = JsonDocument.Parse(new ClaudeDesktopSetup(instructions, "C:\\Games\\FlightGuide.ClaudeTools.exe").SettingsEntry()).RootElement;

        var server = entry.GetProperty("mcpServers").GetProperty("FlightGuide");
        Assert.Equal("C:\\Games\\FlightGuide.ClaudeTools.exe", server.GetProperty("command").GetString());
        Assert.False(server.TryGetProperty("args", out _));
        Assert.False(entry.GetProperty("mcpServers").TryGetProperty("flightguide", out _));
    }
}
