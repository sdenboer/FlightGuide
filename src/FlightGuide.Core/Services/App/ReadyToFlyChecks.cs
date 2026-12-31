using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Conversation;

namespace FlightGuide.Core.Services.App;

/// <summary>The "Ready to fly?" checks: each part of FlightGuide tested, and how to fix what is not working.</summary>
public sealed class ReadyToFlyChecks(
    ITourGuide guide,
    IDataFiles dataFiles,
    PushToTalk pushToTalk,
    IDesktopToolUse toolUse,
    ISettingsStore settings,
    ISecretStore secrets,
    VoiceChat voiceChat)
{
    private const string DownloadData = "Data: Download";

    public IReadOnlyList<CheckResult> Run()
    {
        var checks = new List<(string Name, Func<CheckResult> Check)>
        {
            ("Your settings", SettingsFiles),
            ("MSFS", Msfs),
            ("Map", () => Database("Map", dataFiles.Read().Map.Built)),
            ("Wikipedia", () => Database("Wikipedia", dataFiles.Read().Wikipedia.Built)),
            ("Borders", Borders),
            ("Lookups", Lookups),
        };
        checks.AddRange(GuideChecks(settings.Current));
        var results = checks.Select(entry => Safely(entry.Name, entry.Check)).ToList();

        // With data missing, the lookups fail for that reason, and the rows of the data already say so.
        if (results.Any(result => result.Fix == DownloadData))
        {
            results.RemoveAll(result => result.Name == "Lookups");
        }

        return results;
    }

    private List<(string Name, Func<CheckResult> Check)> GuideChecks(GuideSettings now)
    {
        if (!now.UseAi)
        {
            return [("Voice", VoiceWorks)];
        }

        return
        [
            (Hotkey.PushToTalk.Label, PushToTalkWorks),
            .. now.Ai() is { } ai ? [("AI", () => GuideThroughTheApi(ai))] : DesktopChecks(),
        ];
    }

    private static CheckResult Safely(string name, Func<CheckResult> check)
    {
        try
        {
            return check();
        }
        catch (Exception problem)
        {
            return new CheckResult(name, false, problem.Message, "See Log");
        }
    }

    private List<(string Name, Func<CheckResult> Check)> DesktopChecks() =>
    [
        ("Claude Desktop", ClaudeDesktopTools),
    ];

    private CheckResult SettingsFiles() => settings.Problems.Count == 0
        ? new CheckResult("Your settings", true, "read", "")
        : new CheckResult("Your settings", false, string.Join(" ", settings.Problems), "Repair the file in an editor; FlightGuide reads it again by itself.");

    private CheckResult Msfs()
    {
        var guideBook = guide.CurrentGuideBook();
        return guideBook.IsOk()
            ? new CheckResult("MSFS", true, "connected, flying", "")
            : new CheckResult("MSFS", null, guideBook.Status, "Start a flight");
    }

    private static CheckResult Database(string name, string? built)
    {
        return built is null
            ? new CheckResult(name, false, "not downloaded yet", DownloadData)
            : new CheckResult(name, true, $"version {DataVersion.Of(built)}", "");
    }

    private CheckResult Borders()
    {
        var borders = dataFiles.Read().Borders;
        return borders.There
            ? new CheckResult("Borders", true, $"{borders.Regions} provinces and states", "")
            : new CheckResult("Borders", false, "not downloaded yet", DownloadData);
    }

    private CheckResult Lookups()
    {
        var problems = guide.CurrentGuideBook().LookupProblem;
        return string.IsNullOrEmpty(problems)
            ? new CheckResult("Lookups", true, "all fine", "")
            : new CheckResult("Lookups", false, problems, "See Log");
    }

    private CheckResult PushToTalkWorks()
    {
        var key = settings.Current.PttKey;
        if (key.Length == 0)
        {
            return new CheckResult(Hotkey.PushToTalk.Label, null, "no key", $"Settings, Voice and microphone: {Hotkey.PushToTalk.Label}");
        }

        var state = pushToTalk.State;
        return state.Problem is not null
            ? new CheckResult(Hotkey.PushToTalk.Label, false, state.Problem, "Switch on your headset, or pick another microphone at Settings, Voice and microphone.")
            : new CheckResult(Hotkey.PushToTalk.Label, true, key, "");
    }

    private CheckResult ClaudeDesktopTools()
    {
        var seen = toolUse.Seen();
        if (seen.Started is null)
        {
            return new CheckResult(
                "Claude Desktop", false, "Claude Desktop has never started them",
                "Do step 2 at Settings, Guide: press \"Copy setup\", paste it in Claude Desktop (Settings, Developer, Edit Config), then quit and restart Claude Desktop.");
        }

        var used = seen.Used is null ? ", not used yet" : $", last used {seen.Used}";
        return new CheckResult("Claude Desktop", true, $"Claude Desktop started them {seen.Started}{used}", "");
    }

    private CheckResult GuideThroughTheApi(GuideAi ai)
    {
        const string Name = "AI";
        if (secrets.Load(ai.KeyName).Length == 0)
        {
            return new CheckResult(Name, false, $"no {ai.Name} key", "Settings, Guide: API key");
        }

        if (voiceChat.IsKeyRefused())
        {
            return new CheckResult(Name, false, $"{ai.Name} refuses your key", "Settings, Guide: API key");
        }

        var status = voiceChat.State().Status;
        return status.Phase == GuidePhase.Ready ? new CheckResult(Name, true, status.Text, "") : NotReady(Name, status, "See Settings, Guide.");
    }

    private CheckResult VoiceWorks()
    {
        const string Name = "Voice";
        const string Fix = "Press \"Test voice\" at Settings, Voice.";
        var guideNow = voiceChat.State();
        if (guideNow.Voice.Problem is { } problem)
        {
            return new CheckResult(Name, false, problem, Fix);
        }

        return guideNow.Voice.Ready ? new CheckResult(Name, true, "ready", "") : NotReady(Name, guideNow.Status, Fix);
    }

    /// <summary>Loading is not a problem to fix: it is "not checked yet" and turns green by itself.</summary>
    private static CheckResult NotReady(string name, GuideStatus status, string fix) => status.Phase == GuidePhase.Loading
        ? new CheckResult(name, null, status.Text, "")
        : new CheckResult(name, false, status.Text, fix);
}

/// <summary>Ok is null for "not checked".</summary>
public sealed record CheckResult(string Name, bool? Ok, string Detail, string Fix);
