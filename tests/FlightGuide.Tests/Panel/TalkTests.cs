namespace FlightGuide.Tests.Panel;

/// <summary>The line next to the talk button (talk.js), and what a request that goes wrong does to it (server.js).</summary>
public class TalkTests
{
    private const string Stand = """
        const Panel = {status: {uses_ai: true, ptt_enabled: true, ptt: {live: false}, voice_chat: {status: {phase: 'Ready'}, voice: {}}}};
        const Date = {now: () => now};
        let status = 200;
        const fetch = () => Promise.resolve({ok: status === 200, status: status, json: () => ({fine: true})});
        const line = () => { Talk.draw(); return byId('talkText').textContent; };
        """;

    private readonly PanelScripts panel = new();

    public TalkTests()
    {
        panel.Execute(Stand);
        panel.LoadFromPage("elements.js");
        panel.LoadFromPage("server.js");
        panel.LoadFromPage("talk.js");
    }

    [Fact]
    public void A_request_that_FlightGuide_refuses_is_an_error_and_not_an_answer()
    {
        Assert.Equal("true, Error: /api/tour answered 500", panel.Run("""
            const answer = await post('/api/tour', {});
            status = 500;
            return answer.fine + ', ' + await post('/api/tour', {}).catch(String);
            """));
    }

    [Fact]
    public void Something_that_went_wrong_shows_for_a_few_seconds()
    {
        Assert.Equal("Something went wrong, ", panel.Run("""
            Talk.showFailure();
            const shown = line();
            await wait(5000);
            return shown + ', ' + line();
            """));
    }
}
