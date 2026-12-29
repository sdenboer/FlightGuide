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
}
