using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Tests.Conversation;

public class InstructionTextTests
{
    [Fact]
    public void The_pilots_name_comes_from_the_settings_and_the_line_is_left_out_without_one()
    {
        var template = "I'm the pilot.\nMy name is {pilot}. Use it sometimes.\n";

        Assert.Equal("I'm the pilot.\nMy name is Dana. Use it sometimes.\n", InstructionText.ForApi(template, "Dana"));
        Assert.Equal("I'm the pilot.\n", InstructionText.ForApi(template));
        Assert.Equal("I'm the pilot.\n", InstructionText.ForClaudeDesktop(template, ""));
    }

    [Fact]
    public void Lines_of_one_tone_are_only_there_in_that_tone_and_claude_desktop_is_never_sassy()
    {
        var template = "Both.\n[normal] Kind.\n[sassy] Sharp.\n[api] [normal] Kind, API.\n[api] [sassy] Sharp, API.\n[desktop] Desktop.\n";

        Assert.Equal("Both.\nKind.\nKind, API.\n", InstructionText.ForApi(template));
        Assert.Equal("Both.\nSharp.\nSharp, API.\n", InstructionText.ForApi(template, isSassy: true));
        Assert.Equal("Both.\nKind.\nDesktop.\n", InstructionText.ForClaudeDesktop(template));
    }
}
