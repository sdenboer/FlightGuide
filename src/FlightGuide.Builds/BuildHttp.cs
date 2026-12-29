namespace FlightGuide.Builds;

/// <summary>The web client of the builds. Wikimedia and Wikidata want to know who is asking, so it says what it is (and nothing more).</summary>
internal static class BuildHttp
{
    public static HttpClient Create()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"FlightGuide-data-builder/{AppVersion.Number} ({AppVersion.ProjectPage}; occasional dump download)");
        return http;
    }
}
