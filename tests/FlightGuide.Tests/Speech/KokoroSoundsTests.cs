using FlightGuide.Speech;

namespace FlightGuide.Tests.Speech;

/// <summary>The guide's IPA for local names, fitted to Kokoro's sounds with PanPhon (the table in the exe).</summary>
public class KokoroSoundsTests
{
    private static readonly Lazy<KokoroSounds> Sounds = new(() => KokoroSounds.Load());

    [Fact]
    public void A_name_kokoro_can_say_passes_through_unchanged()
    {
        Assert.Equal("Below us is [Kamerik](/kˈaːmərɪk/).", Sounds.Value.Fit("Below us is [Kamerik](/kˈaːmərɪk/)."));
    }

    [Fact]
    public void The_icelandic_y_becomes_the_nearest_sayable_vowel()
    {
        Assert.Equal("[Akureyri](/ˈaːkœrˌeiːrɪ/)", Sounds.Value.Fit("[Akureyri](/ˈaːkʏrˌeiːrɪ/)"));
    }

    [Fact]
    public void The_romanian_half_vowel_o_becomes_o()
    {
        Assert.Equal("That's [Sighișoara](/siɡiʃˈoara/).", Sounds.Value.Fit("That's [Sighișoara](/siɡiʃˈo̯ara/)."));
    }

    [Fact]
    public void The_flap_is_not_kept_because_misaki_would_rewrite_it()
    {
        var fitted = Sounds.Value.FitIpa("ɾ");

        Assert.NotEqual("ɾ", fitted);
        Assert.Equal("r", fitted);
    }

    [Theory]
    [InlineData("kaˌsteːl də ˈhaːr", "kastˌeːl də hˈaːr")]
    [InlineData("ˈɛisəlˌstɛin", "ˈɛisəlstˌɛin")]
    [InlineData("ˈkweŋka", "kwˈeŋka")]
    public void Stress_moves_from_before_the_syllable_to_right_before_its_vowel(string dictionaryStyle, string kokoroStyle)
    {
        Assert.Equal(kokoroStyle, Sounds.Value.FitIpa(dictionaryStyle));
    }

    [Fact]
    public void Dots_between_syllables_are_removed_but_the_full_stop_of_the_sentence_stays()
    {
        Assert.Equal("That's [Nieuwegein](/nˈiʋəɣɛin/).", Sounds.Value.Fit("That's [Nieuwegein](/nˈi.ʋə.ɣɛin/)."));
    }

    [Fact]
    public void Stress_moves_to_the_r_of_brno_which_carries_the_syllable()
    {
        Assert.StartsWith("bˈ", Sounds.Value.FitIpa("ˈbr̩no"));
    }

    [Fact]
    public void Text_without_markup_is_left_alone()
    {
        Assert.Equal("Chongqing sprawls over the hills.", Sounds.Value.Fit("Chongqing sprawls over the hills."));
    }
}
