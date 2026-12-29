namespace FlightGuide.Web;

/// <summary>The files of the pages and the panel (scripts, styles and pictures). They are inside the exe, put there from the Web folder.</summary>
internal static class PageFiles
{
    private static readonly Dictionary<string, string> ContentTypes = new()
    {
        [".html"] = "text/html; charset=utf-8",
        [".css"] = "text/css; charset=utf-8",
        [".js"] = "text/javascript; charset=utf-8",
        [".svg"] = "image/svg+xml",
    };

    /// <summary>A font of Windows itself, for the toolbar panel: the sim's browser does not see them, and its own font misses letters like ü.</summary>
    public static IResult WindowsFont(string fileName) =>
        Results.File(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), fileName), "font/ttf");

    /// <summary>One file, or a 404 when the page has no such file.</summary>
    public static IResult Read(string name)
    {
        if (!ContentTypes.TryGetValue(Path.GetExtension(name), out var contentType))
        {
            return Results.NotFound();
        }

        var resourceName = "FlightGuide.Web/" + name.Replace('/', '\\');      // the build names subfolders with a backslash
        using var file = typeof(PageFiles).Assembly.GetManifestResourceStream(resourceName);
        if (file is null)
        {
            return Results.NotFound();
        }

        using var bytes = new MemoryStream();
        file.CopyTo(bytes);
        return Results.Bytes(bytes.ToArray(), contentType);
    }
}
