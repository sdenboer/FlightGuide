using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Tests.Conversation;

public class NameMarkupTests
{
    [Fact]
    public void The_page_shows_only_the_names()
    {
        Assert.Equal("From Utrecht to 's-Hertogenbosch.", NameMarkup.Plain("From [Utrecht](/ˈytrɛxt/) to ['s-Hertogenbosch](/sˌɛrtoːɣənbˈɔs/)."));
    }

    [Fact]
    public void Text_without_markup_stays_as_it_is()
    {
        Assert.Equal("The [Point out] marker and a/b (c) stay.", NameMarkup.Plain("The [Point out] marker and a/b (c) stay."));
    }

    /// <summary>All of these were really written by an AI in the test flights.</summary>
    [Theory]
    [InlineData("the border between Blois [blwa] and Anjou [ɑ̃ʒu].", "the border between Blois and Anjou.")]
    [InlineData("the Château de Chaumont-sur-Loire [ʃɑto d(ə) ʃomɔ̃ syʁ lwaʁ], perched", "the Château de Chaumont-sur-Loire, perched")]
    [InlineData("Jacques Clément [ʒak klɑ̃mɑ̃] and the Duke of Guise [ɡiːz]", "Jacques Clément and the Duke of Guise")]
    [InlineData("built by Odo [odo]", "built by Odo")]
    [InlineData("about [Blois](/blˈoːɪs/) [blwa], ahead", "about [Blois](/blˈoːɪs/), ahead")]
    [InlineData("Glerárkirkja [ˈklɛːrˌaurˌcʰɪr̥ca], Sven", "Glerárkirkja, Sven")]
    [InlineData("the site of [Fectio](/fˈɛktjoː).", "the site of Fectio.")]
    [InlineData("glimpse of [Het Loo Palace](/paːˈlɛis ɦɛt ˈloː). It was", "glimpse of Het Loo Palace. It was")]
    [InlineData("the dungeons of [Vredenburg](/ˈvrēdənˌbœr(ə)x/) castle", "the dungeons of Vredenburg castle")]
    [InlineData("[Vaassen](/ˈvaːsə(n)/) and [Epe](/ˈeːpə/)", "Vaassen and [Epe](/ˈeːpə/)")]
    [InlineData("was [Desiderius Erasmus](/dɛsɪˈdɪəriəs ɪˈræzməs], who spent", "was Desiderius Erasmus, who spent")]
    [InlineData("In [1736](/ˈnʌɪntiːn ˈθɜːtiːˌsɪks/), a party from the fort", "In 1736, a party from the fort")]
    public void Loose_and_broken_pronunciation_is_taken_out(string written, string kept)
    {
        Assert.Equal(kept, NameMarkup.WithoutLooseIpa(written));
    }

    [Theory]
    [InlineData("From [Utrecht](/ˈytrɛxt/) to ['s-Hertogenbosch](/sˌɛrtoːɣənbˈɔs/), and on to [Akureyri](/ˈaːkʏrˌeiːrɪ/).")]
    [InlineData("The [Point out] marker, a/b (c), [Hawaiʻi] and the castle [now a museum] stay.")]
    [InlineData("It was the old [sic] harbour, wasn't it? About 50/50 (or so).")]
    public void Good_markup_and_ordinary_text_stay(string text)
    {
        Assert.Equal(text, NameMarkup.WithoutLooseIpa(text));
    }

    [Fact]
    public void Lists_each_name_with_its_ipa()
    {
        Assert.Equal(["Trajectum /traˈjɛktum/", "Lek /lɛk/"], NameMarkup.Pairs("Old [Trajectum](/traˈjɛktum/) on the [Lek](/lɛk/), near Zeist."));
    }
}
