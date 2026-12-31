using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Settings;

namespace FlightGuide;

/// <summary>
/// A zip to send along when something does not work: the errors in the log, and the settings that are not the default. It has no
/// conversation, position, key or name of the pilot in it, because it can end up on a public page.
/// </summary>
/// <param name="show">Gets the path of the new zip.</param>
internal sealed partial class ProblemReport(
    string logFile, string reportsFolder, ISettingsStore settings, Func<IReadOnlyList<string>> header, IClock clock, Action<string> show)
{
    private const int ReportsKept = 10;
    private const string AnyReport = "report-????-??-??-????.zip";

    public void Create()
    {
        Directory.CreateDirectory(reportsFolder);
        var path = Path.Combine(reportsFolder, $"report-{clock.Now.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture)}.zip");
        using (var zip = new ZipArchive(File.Create(path), ZipArchiveMode.Create))
        {
            Add(zip, "settings.txt", [.. header(), "", .. SettingsFile.Changes(new GuideSettings(), settings.Current)]);
            Add(zip, "flightguide.log", LogWithoutDetail());
        }

        RemoveOldReports();
        show(path);
    }

    /// <summary>What the pilot and the guide say, and where the plane is, is only in the detail.</summary>
    private IEnumerable<string> LogWithoutDetail()
    {
        if (!File.Exists(logFile))
        {
            yield break;
        }

        // FlightGuide goes on writing in it.
        using var log = new StreamReader(new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        var isDetail = false;
        while (log.ReadLine() is { } line)
        {
            if (StartOfEntry().IsMatch(line))
            {
                isDetail = StartOfDetail().IsMatch(line);
            }

            if (!isDetail)
            {
                yield return line;
            }
        }
    }

    private void Add(ZipArchive zip, string name, IEnumerable<string> lines)
    {
        using var file = new StreamWriter(zip.CreateEntry(name).Open());
        foreach (var line in lines)
        {
            file.WriteLine(WithoutNames(line));
        }
    }

    /// <summary>The name of the Windows user is in the path of many files.</summary>
    private string WithoutNames(string line)
    {
        foreach (var name in new[] { settings.Current.PilotName, Environment.UserName }.Where(name => !string.IsNullOrWhiteSpace(name)))
        {
            line = Regex.Replace(line, $@"(?<!\w){Regex.Escape(name.Trim())}(?!\w)", "(name)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        return line;
    }

    private void RemoveOldReports()
    {
        foreach (var old in Directory.GetFiles(reportsFolder, AnyReport).OrderDescending(StringComparer.Ordinal).Skip(ReportsKept))
        {
            File.Delete(old);
        }
    }

    /// <summary>The other lines belong to the entry above them, such as the steps of an error.</summary>
    [GeneratedRegex(@"^\d{4}-\d\d-\d\d ")]
    private static partial Regex StartOfEntry();

    [GeneratedRegex(@"^\d{4}-\d\d-\d\d \[\d\d:\d\d:\d\d\] " + ActivityLog.DetailIndent)]
    private static partial Regex StartOfDetail();
}
