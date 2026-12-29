namespace FlightGuide.Tests.App;

public class AppVersionTests
{
    [Fact]
    public void The_version_has_three_numbers_and_leads_to_its_source()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+$", AppVersion.Number);
        Assert.StartsWith(AppVersion.ProjectPage, AppVersion.SourcePage);
    }
}
