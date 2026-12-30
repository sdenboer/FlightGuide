using FlightGuide.Core.Services.Conversation;
using FlightGuide.Files;

namespace FlightGuide.Tests.Conversation;

/// <summary>The instructions that come with FlightGuide, split for the two modes.</summary>
public class ShippedInstructionsTests
{
    private const string OwnKnowledge = "use your own knowledge too";

    private static readonly string Template = new InstructionsInTheExe().Template();

    [Fact]
    public void Only_api_mode_hears_about_the_wikipedia_texts()
    {
        Assert.Contains("[Facts]", InstructionText.ForApi(Template));
        Assert.DoesNotContain("[Facts]", InstructionText.ForClaudeDesktop(Template));
    }

    [Fact]
    public void Only_api_mode_says_how_local_names_sound()
    {
        Assert.Contains("[Utrecht](/ˈytrɛxt/)", InstructionText.ForApi(Template));
        Assert.DoesNotContain("[Utrecht](/", InstructionText.ForClaudeDesktop(Template));
    }

    [Fact]
    public void The_question_about_a_selected_place_says_how_long_the_answer_may_be()
    {
        Assert.Contains("{sentences}", new InstructionsInTheExe().ForSelectedPlace());
    }

    [Fact]
    public void Both_modes_take_the_side_from_the_guide_book_and_only_api_mode_gets_the_places_of_one_side()
    {
        foreach (var text in new[] { InstructionText.ForApi(Template), InstructionText.ForClaudeDesktop(Template) })
        {
            Assert.Contains("comes only from its \"side\"", text);
        }

        Assert.Contains("[That side]", InstructionText.ForApi(Template));
        Assert.DoesNotContain("[That side]", InstructionText.ForClaudeDesktop(Template));
    }

    [Fact]
    public void Only_claude_desktop_may_use_its_own_knowledge()
    {
        Assert.DoesNotContain(OwnKnowledge, InstructionText.ForApi(Template));
        Assert.Contains(OwnKnowledge, InstructionText.ForClaudeDesktop(Template));
    }

    [Fact]
    public void The_examples_are_said_to_be_from_other_flights()
    {
        Assert.Contains("never retell their stories", InstructionText.ForApi(Template));
        Assert.Contains("never retell their stories", InstructionText.ForClaudeDesktop(Template));
    }

    [Fact]
    public void The_instructions_and_tool_texts_never_say_notes()
    {
        var toolTexts = typeof(ToolTexts).GetFields().Select(field => (string)field.GetRawConstantValue()!);
        foreach (var text in toolTexts.Append(Template).Append(new InstructionsInTheExe().ForSelectedPlace()))
        {
            Assert.DoesNotContain("notes", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void No_marker_is_left_in_either_mode()
    {
        foreach (var text in new[] { InstructionText.ForApi(Template), InstructionText.ForClaudeDesktop(Template) })
        {
            Assert.DoesNotContain("[api]", text);
            Assert.DoesNotContain("[desktop]", text);
        }
    }
}
