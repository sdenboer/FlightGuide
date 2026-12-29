using System.Net;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;
using FlightGuide.Updates;

namespace FlightGuide.Tests.App;

public class AppUpdateTests
{
    [Theory]
    [InlineData("v1.2.0", "1.2.0")]
    [InlineData("v1.10.0", "1.10.0")]
    [InlineData("v1.1.0", null)]
    [InlineData("v1.0.9", null)]
    public void Only_a_newer_release_is_an_update(string tag, string? expected)
    {
        Assert.Equal(expected, UpdateAfter(HttpStatusCode.OK, $$"""{"tag_name":"{{tag}}"}""").NewVersion);
    }

    [Fact]
    public void When_GitHub_does_not_answer_there_is_no_update_and_no_error()
    {
        Assert.Null(UpdateAfter(HttpStatusCode.Forbidden, "").NewVersion);
    }

    private static AppUpdate UpdateAfter(HttpStatusCode status, string answer)
    {
        var handler = new FakeHttpHandler((_, _) => new HttpResponseMessage(status) { Content = new StringContent(answer) });
        var update = new AppUpdate(new GitHubReleases(new HttpClient(handler), "1.1.0"), new ActivityLog(new FakeClock(), new ListLogWriter()));
        update.Check();
        return update;
    }
}
