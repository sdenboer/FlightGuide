using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Web;

public class SettingsPageTests
{
    private readonly FakeSettings store = new();
    private readonly FakeSecretStore secrets = new();
    private readonly SettingsEditor page;

    public SettingsPageTests() => page = new SettingsEditor(store, secrets, FakeModelCatalog.NoChoices);

    [Fact]
    public void Keys_show_only_their_last_four_characters()
    {
        secrets.Keys["CLAUDE_API_KEY"] = "sk-ant-secret-1234";

        var read = page.Read();

        Assert.Equal("••••1234", read.ClaudeApiKeyEnd);
        Assert.Equal("", read.SerperApiKeyEnd);
    }

    [Fact]
    public void A_new_key_goes_to_the_secret_store_and_not_into_the_settings()
    {
        page.SaveKey(GuideAi.Claude.KeyName, "  sk-new  ");

        Assert.Equal("sk-new", secrets.Keys["CLAUDE_API_KEY"]);
    }

    [Fact]
    public void The_hidden_old_key_sent_back_changes_nothing()
    {
        secrets.Keys["CLAUDE_API_KEY"] = "sk-ant-secret-1234";

        page.SaveKey(GuideAi.Claude.KeyName, "••••1234");

        Assert.Equal("sk-ant-secret-1234", secrets.Keys["CLAUDE_API_KEY"]);
    }

    [Fact]
    public void An_empty_key_removes_it()
    {
        secrets.Keys["SERPER_API_KEY"] = "old";

        page.SaveKey(SettingsEditor.SerperKeyName, "");

        Assert.Equal("", secrets.Keys["SERPER_API_KEY"]);
    }

    [Fact]
    public void What_is_not_sent_stays_as_it_is()
    {
        store.Current = new GuideSettings { PttKey = "F9", MicName = "Dream" };

        page.Save(now => now with { PttBeeps = false });

        Assert.Equal(("F9", "Dream", false), (store.Current.PttKey, store.Current.MicName, store.Current.PttBeeps));
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(0.2, 1)]
    [InlineData(50, 15)]
    public void Around_you_is_between_one_and_fifteen_miles(double sent, double saved)
    {
        page.Save(now => now with { AroundNm = sent });

        Assert.Equal(saved, store.Current.AroundNm);
    }

    [Fact]
    public void The_custom_ranges_stay_between_their_limits()
    {
        page.Save(now => now with { LookupAheadNm = 500, CourseAheadNm = 0, CourseWindowSeconds = 5000 });

        Assert.Equal((60.0, 3.0, 1200), (store.Current.LookupAheadNm, store.Current.CourseAheadNm, store.Current.CourseWindowSeconds));
    }

    [Fact]
    public void A_number_you_set_outside_the_limits_in_a_file_stays_when_you_change_something_else()
    {
        store.Current = new GuideSettings { AroundNm = 20, SpeaksUpSeconds = 5 };

        page.Save(now => now with { PttBeeps = false });

        Assert.Equal((20.0, 5), (store.Current.AroundNm, store.Current.SpeaksUpSeconds));
    }

    [Fact]
    public void Ranges_that_are_not_sent_stay_as_they_are()
    {
        store.Current = new GuideSettings { LookupAheadNm = 30, AroundNm = 4, CourseAheadNm = 25, CourseWindowSeconds = 200 };

        page.Save(now => now with { PttBeeps = false });

        Assert.Equal((30.0, 4.0, 25.0, 200), (store.Current.LookupAheadNm, store.Current.AroundNm, store.Current.CourseAheadNm, store.Current.CourseWindowSeconds));
    }

    [Fact]
    public void Speaking_up_the_towns_and_the_voice_speed_stay_between_their_limits()
    {
        page.Save(now => now with { SpeaksUpSeconds = 1, NearbyTownsNm = 500, VoiceSpeed = 9 });

        Assert.Equal((10, 50.0, 2.0), (store.Current.SpeaksUpSeconds, store.Current.NearbyTownsNm, store.Current.VoiceSpeed));
    }

    [Fact]
    public void Switching_ai_off_and_on_changes_nothing_else()
    {
        store.Current = new GuideSettings { GuideMode = "openai", PilotName = "Amelia" };
        var before = store.Current;

        page.Save(now => now with { UseAi = false });
        Assert.Equal(before with { UseAi = false }, store.Current);

        page.Save(now => now with { UseAi = true });
        Assert.Equal(before, store.Current);
    }

    [Theory]
    [InlineData(true, "api", true, true)]
    [InlineData(true, "desktop", false, false)]
    [InlineData(false, "api", false, true)]
    [InlineData(false, "desktop", false, true)]
    public void Who_answers_and_who_talks(bool useAi, string mode, bool answersThroughApi, bool talksItself)
    {
        var now = new GuideSettings { UseAi = useAi, GuideMode = mode };

        Assert.Equal((answersThroughApi, talksItself), (now.AnswersThroughApi(), now.TalksItself()));
    }

    [Fact]
    public void The_guide_is_not_sassy_until_you_turn_it_on_and_it_stays_that_way()
    {
        Assert.False(store.Current.Sassy);

        page.Save(now => now with { GuideMode = "api", Sassy = true });

        Assert.True(store.Current.Sassy);
        Assert.True(store.Current.IsSassy());
        Assert.False((store.Current with { UseAi = false }).IsSassy());
        Assert.False((store.Current with { GuideMode = "desktop" }).IsSassy());
    }

    [Fact]
    public void Stories_are_off_until_you_switch_them_on()
    {
        Assert.False(store.Current.Stories);

        page.Save(now => now with { Stories = true });
        Assert.True(store.Current.Stories);

        page.Save(now => now with { PttBeeps = false });
        Assert.True(store.Current.Stories);
    }

    [Theory]
    [InlineData(20 * 60, 20 * 60)]
    [InlineData(1, 60)]
    [InlineData(1_000_000, 60 * 60)]
    public void The_wait_for_a_story_is_kept_and_stays_between_its_limits(int sent, int kept)
    {
        page.Save(now => now with { StoryAfterSeconds = sent });
        page.Save(now => now with { PttBeeps = false });

        Assert.Equal(kept, store.Current.StoryAfterSeconds);
    }

    [Fact]
    public void Follow_up_phrases_are_kept_once_and_only_with_words_and_may_all_go()
    {
        Assert.Equal(["tell me more"], store.Current.FollowUpPhrases);

        page.Save(now => now with { FollowUpPhrases = ["tell me more", " Go on ", "Tell me more!", "?", ""] });
        Assert.Equal(["tell me more", "Go on"], store.Current.FollowUpPhrases);

        page.Save(now => now with { PilotName = "Amelia" });
        Assert.Equal(["tell me more", "Go on"], store.Current.FollowUpPhrases);

        page.Save(now => now with { FollowUpPhrases = [] });
        Assert.Empty(store.Current.FollowUpPhrases);
    }

    [Fact]
    public void Hidden_places_are_kept_with_their_spot_in_the_order_of_their_names()
    {
        page.Hide(new HiddenPlace("Vecht", 52.1, 5.1));
        page.Hide(new HiddenPlace("amersfoort", 52.2, 5.4));
        page.Hide(new HiddenPlace("Vecht", 52.1, 5.1));

        Assert.Equal([new HiddenPlace("amersfoort", 52.2, 5.4), new HiddenPlace("Vecht", 52.1, 5.1)], store.Current.HiddenPlaces);
    }
}
