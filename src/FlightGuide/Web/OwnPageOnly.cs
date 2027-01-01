using FlightGuide.Core.Services.Logging;


namespace FlightGuide.Web;

/// <summary>
/// Refuses what other websites send. Any website that is open in a browser on this PC can send requests to 127.0.0.1, and could otherwise
/// change settings, delete downloads or start an answer. The FlightGuide page itself is let in wherever it is shown, also in a frame.
/// </summary>
internal static class OwnPageOnly
{
    public static Func<HttpContext, RequestDelegate, Task> RefuseOthers(ActivityLog log) => async (context, next) =>
    {
        if (IsFromAnotherWebsite(context.Request))
        {
            log.Detail($"page: refused a request from {SenderOf(context.Request)} to {context.Request.Host}");
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await next(context);
    };

    /// <summary>
    /// A browser says in Origin which website sends something, and a website cannot change that. Programs, such as Claude Desktop's tools,
    /// send none. The host is checked too, because a website can point a name of its own at 127.0.0.1.
    /// A picture on a website has no Origin, but a browser of today marks it as not from the own page. The sim's old browser marks nothing.
    /// </summary>
    private static bool IsFromAnotherWebsite(HttpRequest request)
    {
        var origin = request.Headers.Origin.ToString();
        var isOwnPage = origin.Length == 0 || origin == $"{request.Scheme}://{request.Host}";
        return !isOwnPage || IsPartOfAnotherWebsite(request) || request.Host.Host is not ("127.0.0.1" or "localhost");
    }

    /// <summary>Opening FlightGuide itself, from a link or in the frame of the toolbar panel, is not a part of another website.</summary>
    private static bool IsPartOfAnotherWebsite(HttpRequest request) =>
        request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site" && request.Headers["Sec-Fetch-Mode"] != "navigate";

    private static string SenderOf(HttpRequest request) =>
        request.Headers.Origin.Count > 0 ? request.Headers.Origin.ToString() : "another website";
}
