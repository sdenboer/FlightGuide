using FlightGuide.Core.Services.Logging;
using FlightGuide.Speech;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Speech;

public class EspeakPronouncerTests
{
    [Fact]
    public void Without_espeak_names_have_no_ipa_and_the_log_says_so_once()
    {
        var logLines = new ListLogWriter();
        var folderThatIsNotThere = Path.Combine(Path.GetTempPath(), $"flightguide-no-espeak-{Guid.NewGuid():N}");
        var pronouncer = new EspeakPronouncer(folderThatIsNotThere, new ActivityLog(new FakeClock(), logLines));

        Assert.Null(pronouncer.Ipa("Kamerik", "nl"));
        Assert.Null(pronouncer.Ipa("Woerden", "nl"));

        Assert.Contains("espeak-ng is not there", Assert.Single(logLines.Lines));
    }
}
