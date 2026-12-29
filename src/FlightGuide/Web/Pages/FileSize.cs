using System.Globalization;

namespace FlightGuide.Web.Pages;

internal static class FileSize
{
    private const double Gigabyte = 1e9;
    private const double Megabyte = 1e6;
    private const double Kilobyte = 1e3;

    /// <summary>"6.3 GB", "512 MB" or "98 KB"; nothing for a file that is not there.</summary>
    public static string Text(long bytes) => bytes switch
    {
        0 => "",
        >= (long)Gigabyte => string.Create(CultureInfo.InvariantCulture, $"{bytes / Gigabyte:0.0} GB"),
        >= (long)Megabyte => $"{Math.Round(bytes / Megabyte)} MB",
        _ => $"{Math.Ceiling(bytes / Kilobyte)} KB",
    };
}
