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
            log.Detail($"page: refused a request from {context.Request.Headers.Origin} to {context.Request.Host}");
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await next(context);
    };

    /// <summary>
    /// A browser says in Origin which website sends something, and a website cannot change that. Programs, such as Claude Desktop's tools,
    /// send none. The host is checked too, because a website can point a name of its own at 127.0.0.1.
    /// </summary>
    private static bool IsFromAnotherWebsite(HttpRequest request)
    {
        var origin = request.Headers.Origin.ToString();
        var isOwnPage = origin.Length == 0 || origin == $"{request.Scheme}://{request.Host}";
        return !isOwnPage || request.Host.Host is not ("127.0.0.1" or "localhost");
    }
}
