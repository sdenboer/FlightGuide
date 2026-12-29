namespace FlightGuide.Tests.Panel;

/// <summary>The button with your tour and the fame, and the page it opens (tours.js).</summary>
public class ToursTests
{
    /// <summary>The page around it, and an imitation of FlightGuide that keeps what you pick.</summary>
    private const string Stand = """
        const PRESET_ICON = {}, markerSvg = () => '';
        const picked = {
            tour: 'history', tours: [{id: 'history', label: 'History'}, {id: 'my:Castles', label: 'Castles', mine: true}],
            fame: 'national', fame_steps: ['Everything', 'Local', 'National', 'Famous'].map(label => ({id: label.toLowerCase(), label: label})),
        };
        const posts = [];
        let isOff = false, reads = 0;
        const answer = () => wait(20).then(() => { if (isOff) throw new Error('FlightGuide is off'); return copy(picked); });
        const getJson = () => { reads++; return answer(); };
        const post = (address, body) => {
            posts.push(address + ' ' + JSON.stringify(body));
            if (!isOff) Object.assign(picked, body);
            return answer();
        };
        let openPage = null;
        const OverList = {open: (title, page) => { openPage = page; }, close: () => { openPage = null; }};
        const Panel = {refresh: () => {}};
        """;

    private const string Page = """
        const status = async () => {
            Tours.readWhenChanged({flight: {tour: picked.tour + ' focus'}, fame: picked.fame});
            await wait(100);
        };
        const button = () => textsOf(byId('tour')).join(', ');
        const chosen = () => openPage.children[1].children.filter(step => step.className === 'main').map(step => step.textContent).join();
        const press = async text => { buttonIn(openPage, text).onclick(); await wait(100); };
        await status();
        byId('tour').onclick();
        await wait(100);
        """;

    private readonly PanelScripts panel = new();

    public ToursTests()
    {
        panel.Execute(Stand);
        panel.LoadFromPage("elements.js");
        panel.LoadFromPage("tours.js");
    }

    private string Run(string steps) => panel.Run(Page + steps);

    [Fact]
    public void The_button_has_both_and_the_page_shows_the_steps_and_then_the_tours()
    {
        Assert.Equal("History, National | Fame, Everything, Local, National, Famous, My tours, Castles, Presets, History | National", Run("""
            return [button(), textsOf(openPage).join(', '), chosen()].join(' | ');
            """));
    }

    [Fact]
    public void A_step_is_picked_and_the_page_stays_open()
    {
        Assert.Equal("""/api/fame {"fame":"famous"} | History, Famous | Famous""", Run("""
            await press('Famous');
            return [posts, button(), chosen()].join(' | ');
            """));
    }

    [Fact]
    public void A_tour_is_picked_and_the_page_closes()
    {
        Assert.Equal("""/api/tour {"tour":"my:Castles"} | Castles, National | closed: true""", Run("""
            await press('Castles');
            return [posts, button(), 'closed: ' + (openPage === null)].join(' | ');
            """));
    }

    [Fact]
    public void Two_quick_presses_leave_the_last_step()
    {
        Assert.Equal("Famous, Famous", Run("""
            buttonIn(openPage, 'Local').onclick();
            await press('Famous');
            return [chosen(), picked.fame_steps.find(step => step.id === picked.fame).label].join(', ');
            """));
    }

    [Theory]
    [InlineData("picked.fame = 'local';", "History, Local")]
    [InlineData("picked.tour = 'my:Castles';", "Castles, National")]
    public void A_change_on_the_desktop_shows_and_without_a_change_nothing_is_read(string change, string expected)
    {
        Assert.Equal($"{expected}, reads 1", Run($$"""
            {{change}}
            reads = 0;
            await status();
            await status();
            return button() + ', reads ' + reads;
            """));
    }

    [Fact]
    public void With_FlightGuide_off_the_old_step_stays()
    {
        Assert.Equal("History, National | National", Run("""
            isOff = true;
            await press('Famous');
            return button() + ' | ' + chosen();
            """));
    }
}
