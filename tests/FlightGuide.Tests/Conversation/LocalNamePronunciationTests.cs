using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Speech;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Conversation;

public class LocalNamePronunciationTests
{
    private sealed class FakePronouncer : IPronouncer
    {
        private static readonly string[] English = ["The", "Dom", "Tower", "Main", "Street", "Big", "Castle", "Rotterdam", "Amsterdam", "Airport"];

        public List<(string Text, string Language)> Asked { get; } = [];

        public bool IsEnglishWord(string word) => English.Contains(word);

        public string? Ipa(string text, string language)
        {
            Asked.Add((text, language));
            return $"{language}:{text.ToLowerInvariant()}";
        }
    }

    private static readonly LocalName[] Nearby =
    [
        new("Jutphaas-Wijkersloot", "nl"),
        new("Nieuwegein", "nl"),
        new("Dom Tower", "nl"),
        new("Merwedekanaal", "nl"),
        new("Rhein", "de"),
        new("A12", null),
        new("Utrecht", "nl"),
    ];

    [Fact]
    public void A_plain_local_name_gets_the_ipa_of_its_language()
    {
        var pronouncer = new FakePronouncer();
        var (sentence, added) = new LocalNamePronunciation(Nearby).AddMissing("Below us is Jutphaas-Wijkersloot.", pronouncer);

        Assert.Equal("Below us is [Jutphaas-Wijkersloot](/nl:jutphaas-wijkersloot/).", sentence);
        Assert.Single(added);
    }

    [Fact]
    public void Each_name_in_its_own_language_and_known_words_stay_plain()
    {
        var (sentence, added) = new LocalNamePronunciation(Nearby)
            .AddMissing("The Dom Tower, the Rhein and Utrecht's canals, past the A12.", new FakePronouncer());

        Assert.Equal("The Dom Tower, the [Rhein](/de:rhein/) and [Utrecht](/nl:utrecht/)'s canals, past the A12.", sentence);
        Assert.Equal(2, added.Count);
    }

    [Fact]
    public void What_the_guide_marked_itself_is_kept()
    {
        var pronouncer = new FakePronouncer();
        var (sentence, added) = new LocalNamePronunciation(Nearby)
            .AddMissing("[Nieuwegein](/nˈiʋəɣɛin/) sits on the Merwedekanaal.", pronouncer);

        Assert.Equal("[Nieuwegein](/nˈiʋəɣɛin/) sits on the [Merwedekanaal](/nl:merwedekanaal/).", sentence);
        Assert.Single(added);
        Assert.DoesNotContain(pronouncer.Asked, asked => asked.Text == "Nieuwegein");
    }

    [Fact]
    public void Without_a_local_language_nearby_nothing_changes()
    {
        var (sentence, added) = new LocalNamePronunciation([new("Main Street", null), new("Big Castle", null)])
            .AddMissing("Main Street runs past Big Castle.", new FakePronouncer());

        Assert.Equal("Main Street runs past Big Castle.", sentence);
        Assert.Empty(added);
    }

    [Fact]
    public void Only_the_unknown_word_of_a_name_is_said_the_local_way()
    {
        var (sentence, _) = new LocalNamePronunciation([new("Amsterdam Airport Schiphol", "nl"), new("Rotterdam", "nl")])
            .AddMissing("Amsterdam Airport Schiphol is north of Rotterdam.", new FakePronouncer());

        Assert.Equal("Amsterdam Airport [Schiphol](/nl:schiphol/) is north of Rotterdam.", sentence);
    }

    [Fact]
    public void The_guides_own_ipa_goes_for_a_known_name_and_stays_for_an_unknown_one()
    {
        var sentence = LocalNamePronunciation.WithoutEnglishMarkup("[Rotterdam](/rɔtərˈdɑm/) and [Camperduin](/ˈkɑmpərdœyn/).", new FakePronouncer());

        Assert.Equal("Rotterdam and [Camperduin](/ˈkɑmpərdœyn/).", sentence);
    }

    [Fact]
    public void The_voices_dictionary_knows_rotterdam_and_not_camperduin()
    {
        var pronouncer = new EspeakPronouncer(TestFiles.Repository("lib", "espeak-ng"), new ActivityLog(new FakeClock(), new ListLogWriter()));

        Assert.True(pronouncer.IsEnglishWord("Rotterdam"));
        Assert.False(pronouncer.IsEnglishWord("Camperduin"));
    }

    [Fact]
    public void Espeak_says_sloot_the_dutch_way()
    {
        var folder = TestFiles.Repository("lib", "espeak-ng");

        var ipa = new EspeakPronouncer(folder, new ActivityLog(new FakeClock(), new ListLogWriter())).Ipa("Jutphaas-Wijkersloot", "nl");

        Assert.NotNull(ipa);
        Assert.EndsWith("slˈoːt", ipa);                           // "slote", the long Dutch o
    }

    [Fact]
    public void Espeak_has_every_language_of_the_file()
    {
        var pronouncer = new EspeakPronouncer(TestFiles.Repository("lib", "espeak-ng"), new ActivityLog(new FakeClock(), new ListLogWriter()));

        var languages = TestGuide.Languages.Countries.Values.Concat(TestGuide.Languages.Regions.Values.SelectMany(regions => regions.Values));

        Assert.All(languages.Distinct(), language => Assert.False(string.IsNullOrEmpty(pronouncer.Ipa("Roma", language)), language));
    }
}
