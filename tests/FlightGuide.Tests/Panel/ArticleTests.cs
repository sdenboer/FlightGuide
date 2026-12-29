namespace FlightGuide.Tests.Panel;

/// <summary>The Wikipedia page of a place: the text, and the picture that comes after it (article.js).</summary>
public class ArticleTests
{
    /// <summary>The page around it, and an imitation of FlightGuide: the text takes 20 ms and the picture 200.</summary>
    private const string Stand = """
        const asked = [];
        let isTextOff = false, isPictureOff = false, picture = {image: 'data:x', credit: 'Photo: Jane Doe, CC BY 4.0'};
        const getJson = address => {
            asked.push(address.split('?')[0]);
            const isPicture = address.indexOf('/api/picture') === 0;
            return wait(isPicture ? 200 : 20).then(() => {
                if (isPicture ? isPictureOff : isTextOff) throw new Error('off');
                return isPicture ? picture : [{title: '', level: 1, text: address.indexOf('full=true') > 0 ? 'All of it.' : 'Short.'}];
            });
        };
        let shown = null;
        const OverList = {open: (title, page) => { shown = page; }, isShown: page => page === shown};
        const Panel = {status: {voice_chat: {voice: {}}, ptt: {}}, refresh: () => {}};
        const Talk = {isThinking: () => false, isGuideHere: () => true};
        """;

    private const string Page = """
        const open = name => Article.open({name: name, marker: {wikipedia_link: 'https://en.wikipedia.org/wiki/' + name}});
        const texts = () => textsOf(shown).join(' | ');
        const pictureOf = page => page.children[0].children[1];
        open('Dom');
        const page = shown;
        """;

    private const string From = "From Wikipedia, CC BY-SA 4.0";

    private readonly PanelScripts panel = new();

    public ArticleTests()
    {
        panel.Execute(Stand);
        panel.LoadFromPage("elements.js");
        panel.LoadFromPage("article.js");
    }

    private string Run(string steps) => panel.Run(Page + steps);

    [Fact]
    public void The_text_is_there_first_and_the_picture_follows_under_the_title()
    {
        Assert.Equal($"Dom | Short. | Read more | {From} // Dom | Photo: Jane Doe, CC BY 4.0 | Short. | Read more | {From}", Run("""
            await wait(100);
            const before = texts();
            await wait(200);
            return before + ' // ' + texts();
            """));
    }

    [Fact]
    public void Read_more_keeps_the_picture_and_does_not_ask_for_it_again()
    {
        Assert.Equal($"Dom | Photo: Jane Doe, CC BY 4.0 | All of it. | {From} // /api/article,/api/picture,/api/article", Run("""
            await wait(100);
            buttonIn(shown, 'Read more').onclick();
            await wait(300);
            return texts() + ' // ' + asked;
            """));
    }

    [Theory]
    [InlineData("picture = null;")]
    [InlineData("isPictureOff = true;")]
    public void Without_a_picture_the_page_stays_as_it_was(string cause)
    {
        Assert.Equal($"Dom | Short. | Read more | {From}", Run($"""
            {cause}
            await wait(300);
            return texts();
            """));
    }

    [Fact]
    public void Without_the_text_no_picture_is_asked()
    {
        Assert.Equal("/api/article", Run("""
            isTextOff = true;
            await wait(1000);
            return asked;
            """));
    }

    [Fact]
    public void A_late_picture_does_not_come_in_another_article()
    {
        Assert.Equal($"Zeist | Short. | Read more | {From}", Run("""
            await wait(100);
            picture = {image: 'data:x', credit: 'Of Dom'};
            open('Zeist');
            await wait(150);
            return texts();
            """));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(50, 330)]
    public void Only_when_you_have_scrolled_the_page_moves_along_with_the_picture(int scrolled, int expected)
    {
        Assert.Equal($"{expected}", Run($$"""
            Object.defineProperty(page, 'scrollHeight', {get: () => 1000 + 140 * pictureOf(page).children.length});
            page.scrollTop = {{scrolled}};
            await wait(300);
            return page.scrollTop;
            """));
    }
}
