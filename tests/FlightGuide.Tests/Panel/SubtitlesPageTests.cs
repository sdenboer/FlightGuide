using Jint;

namespace FlightGuide.Tests.Panel;

/// <summary>The subtitles window: its page (subtitles.js) and the frame around it (SubtitlesPanel.js).</summary>
public class SubtitlesPageTests
{
    /// <summary>What FlightGuide answers, how high the words are at a font size, and a window of 100 high.</summary>
    private const string AroundThePage = """
        let isOn = true, text = '', lines = 1;
        const getJson = () => isOn ? Promise.resolve({text: text}) : Promise.reject(new Error('off'));
        const box = document.getElementById('subtitle');
        box.textContent = '';
        Object.defineProperty(box, 'offsetHeight', {get: () => lines * parseInt(box.style.fontSize)});
        window.innerHeight = 100;
        const toAddOn = [];
        window.parent = {postMessage: message => toAddOn.push(message)};
        """;

    /// <summary>The window of the add-on: which addresses its page got, and whether it is shown.</summary>
    private const string AroundTheAddOn = """
        const loaded = [];
        const intervals = [];
        function setInterval(action, milliseconds) { intervals.push(action); return intervals.length; }
        function clearInterval(id) { if (id) intervals[id - 1] = null; }
        function fiveSecondsLater() { intervals.filter(Boolean).forEach(action => action()); }
        panel.page = {set src(address) { loaded.push(address); }};
        const classes = [];
        panel.frame = {classList: {add: name => classes.push(name), remove: name => classes.splice(0, classes.length)}};
        """;

    private const string Address = "http://127.0.0.1:47801/subtitles/index.html";

    [Fact]
    public void A_sentence_is_shown_replaced_and_taken_away()
    {
        Assert.Equal("|One.|Two.|", RunPage("""
            const seen = [box.textContent];
            await Subtitles.start();
            for (const next of ['One.', 'Two.', '']) { text = next; await wait(300); seen.push(box.textContent); }
            return seen.join('|');
            """));
    }

    [Fact]
    public void With_flightguide_off_it_is_empty_and_it_recovers_by_itself()
    {
        Assert.Equal("One.||One.", RunPage("""
            text = 'One.';
            await Subtitles.start();
            const seen = [box.textContent];
            for (const next of [false, true]) { isOn = next; await wait(300); seen.push(box.textContent); }
            return seen.join('|');
            """));
    }

    [Fact]
    public void It_says_hello_once_to_the_window_around_it()
    {
        Assert.Equal("""[{"hello":true}]""", RunPage("await Subtitles.start(); await wait(1000); return JSON.stringify(toAddOn);"));
    }

    [Theory]
    [InlineData(1, "48px")]
    [InlineData(3, "32px")]
    [InlineData(5, "18px")]
    [InlineData(50, "16px")]
    public void The_words_are_as_large_as_fits(int lines, string expected)
    {
        Assert.Equal(expected, RunPage($"text = 'A sentence.'; lines = {lines}; await Subtitles.start(); return box.style.fontSize;"));
    }

    [Fact]
    public void The_words_fit_again_when_the_window_gets_another_size()
    {
        Assert.Equal("32px, 48px", RunPage("""
            const listeners = {};
            window.addEventListener = (name, listener) => { listeners[name] = listener; };
            text = 'A sentence.'; lines = 3;
            await Subtitles.start();
            const before = box.style.fontSize;
            window.innerHeight = 200;
            listeners.resize();
            return before + ', ' + box.style.fontSize;
            """));
    }

    [Fact]
    public void The_window_loads_the_page_until_it_says_hello_and_lets_it_go_when_you_close_it()
    {
        Assert.Equal($"{Address} {Address} -isPageThere {Address} {Address} -", RunAddOn("""
            panel.open();
            fiveSecondsLater();
            const before = loaded.join(' ');
            panel.pageIsThere();
            fiveSecondsLater();
            const during = classes.join() + ' ' + loaded.join(' ');
            panel.close();
            fiveSecondsLater();
            return before + ' -' + during + loaded.slice(2).join(' ') + ' -' + classes.join();
            """));
    }

    private static string RunPage(string steps)
    {
        var scripts = new PanelScripts();
        scripts.Execute(AroundThePage);
        scripts.Execute(File.ReadAllText(Path.Combine(PanelScripts.SubtitlesPageFolder, "subtitles.js")));
        return scripts.Run(steps);
    }

    private static string RunAddOn(string steps)
    {
        var scripts = new PanelScripts();
        var addOn = File.ReadAllText(Path.Combine(PanelScripts.SubtitlesAddOnFolder, "SubtitlesPanel.js"));
        scripts.Execute("{" + addOn + "}");                      // the map's add-on is loaded too, with constants of the same name
        scripts.Execute(AroundTheAddOn);
        return scripts.Run(steps);
    }
}
