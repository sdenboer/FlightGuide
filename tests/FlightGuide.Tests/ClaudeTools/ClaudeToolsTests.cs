using System.ComponentModel;
using System.Reflection;
using FlightGuide.ClaudeTools.App;
using FlightGuide.ClaudeTools.Mcp;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Services.Conversation;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace FlightGuide.Tests.ClaudeTools;

/// <summary>Claude Desktop's tools program only forwards: the right question to the app, the answer back unchanged.</summary>
public class ClaudeToolsTests
{
    private sealed class FakeApp : IAppConnection
    {
        public List<string> Asked { get; } = [];

        public Func<string, string> Answer { get; set; } = _ => "{}";

        public string Get(string pathAndQuery)
        {
            Asked.Add(pathAndQuery);
            return Answer(pathAndQuery);
        }
    }

    private readonly FakeApp app = new();
    private readonly GuideTools tools;

    public ClaudeToolsTests() => tools = new GuideTools(app);

    private static string TextOf(CallToolResult result) => ((TextContentBlock)result.Content.Single()).Text;

    [Fact]
    public void The_guide_book_is_the_answer_of_the_app_unchanged()
    {
        app.Answer = _ => "{\"status\":\"ok\",\"lat\":52.1}";

        var result = tools.GuideBook();

        Assert.Equal([ToolRoutes.GuideBook], app.Asked);
        Assert.Equal("{\"status\":\"ok\",\"lat\":52.1}", TextOf(result));
        Assert.NotEqual(true, result.IsError);
    }

    [Fact]
    public void Look_passes_the_clock_and_the_distance_and_leaves_out_what_is_not_given()
    {
        tools.Look();
        tools.Look(clock: 3);
        tools.Look(2, 1.5);

        Assert.Equal([ToolRoutes.Look, ToolRoutes.Look + "?clock=3", ToolRoutes.Look + "?clock=2&distance_nm=1.5"], app.Asked);
    }

    [Fact]
    public void Find_passes_the_name_safely()
    {
        tools.Find("Sint Jans & Zoon");

        Assert.Equal([ToolRoutes.Find + "?name=Sint%20Jans%20%26%20Zoon"], app.Asked);
    }

    [Fact]
    public void The_flightguide_tool_gives_the_instructions_of_the_app_unchanged()
    {
        app.Answer = _ => "You are my tour guide.";

        var result = tools.Instructions();

        Assert.Equal([ToolRoutes.Instructions], app.Asked);
        Assert.Equal("You are my tour guide.", TextOf(result));
    }

    [Fact]
    public void When_the_app_is_not_running_claude_is_told_so_in_words()
    {
        app.Answer = _ => throw new AppNotRunningException(new HttpRequestException());

        var result = tools.GuideBook();

        Assert.Equal(GuideTools.NotRunning, TextOf(result));
        Assert.NotEqual(true, result.IsError);
    }

    [Fact]
    public void When_the_app_fails_claude_is_told_what_it_said()
    {
        app.Answer = _ => throw new AppFailedException("InvalidOperationException: no map");

        var result = tools.Find("x");

        Assert.Equal("InvalidOperationException: no map", TextOf(result));
        Assert.True(result.IsError);
    }

    [Fact]
    public void The_tools_keep_their_names_and_the_descriptions_claude_knows()
    {
        var found = typeof(GuideTools).GetMethods()
            .Select(method => (Method: method, Tool: method.GetCustomAttribute<McpServerToolAttribute>()))
            .Where(item => item.Tool is not null)
            .ToDictionary(item => item.Tool!.Name!, item => item.Method.GetCustomAttribute<DescriptionAttribute>()!.Description);

        Assert.Equal(["find", "flightguide", "guide_book", "look"], found.Keys.Order());
        Assert.Equal(ToolTexts.Instructions, found["flightguide"]);
        Assert.Equal(ToolTexts.GuideBook, found["guide_book"]);
        Assert.Equal(ToolTexts.Look, found["look"]);
        Assert.Equal(ToolTexts.Find, found["find"]);
    }
}
