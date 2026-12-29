using System.Diagnostics;
using FlightGuide.Articles;
using FlightGuide.Claude;
using FlightGuide.Clock;
using FlightGuide.Community;
using FlightGuide.Core.Domain.Filters;
using FlightGuide.Core.Domain.Settings;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Conversation;
using FlightGuide.Core.Services.Filters;
using FlightGuide.Core.Services.Guide;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Core.Services.Settings;
using FlightGuide.Data;
using FlightGuide.Desktop;
using FlightGuide.Downloads;
using FlightGuide.Files;
using FlightGuide.Gemini;
using FlightGuide.Logging;
using FlightGuide.Loop;
using FlightGuide.ModelsDev;
using FlightGuide.OpenAi;
using FlightGuide.Serper;
using FlightGuide.Settings;
using FlightGuide.Sim;
using FlightGuide.Speech;
using FlightGuide.Updates;
using FlightGuide.Web;
using FlightGuide.Windows;

namespace FlightGuide;

/// <summary>
/// Starts FlightGuide: with a demo flight when you say --demo (or --demo 1 to 10), without a window with --no-window. Claude Desktop's
/// tools and the data builds are programs of their own (FlightGuide.ClaudeTools, FlightGuide.Builds). This is the only place where the
/// parts are put together.
/// </summary>
internal static class Program
{
    private const int PagePort = ToolRoutes.PagePort;
    private const int CouldNotRun = 1;

    private static readonly string EspeakFolder = Path.Combine(AppContext.BaseDirectory, "espeak-ng");
    private static readonly HttpClient WebClient = new() { Timeout = TimeSpan.FromSeconds(60) };

    [STAThread]
    private static int Main(string[] arguments)
    {
        var hasWindow = !arguments.Contains("--no-window");                              // for tests: the page or Ctrl+C stops it
        var problems = new ProblemMessage(hasWindow);
        AppDomain.CurrentDomain.UnhandledException += (_, crash) =>                                 // on another thread: here it would be caught below
            problems.ShowError(((Exception)crash.ExceptionObject).Message, crash.ExceptionObject.ToString()!);
        try
        {
            var folders = AppFolders.Find();
            problems.ErrorFile = folders.Writable(folders.Data, "error.txt");
            var askedFor = RunApp(folders, DemoRoutes.AskedFor(arguments), hasWindow);
            if (askedFor.Removal && !FolderRemoval.Delete(folders.Data))
            {
                problems.Show($"Not everything could be removed. Delete this folder yourself:\n{folders.Data}");
            }
            else if (askedFor.NewProgram is { } newProgram)
            {
                ProgramFiles.Replace(folders.Root, newProgram, Path.Combine(UpdateFolder(folders), "old"));
                Process.Start(Environment.ProcessPath!, arguments);
            }

            return 0;
        }
        catch (CannotStartException problem)
        {
            problems.Show(problem.Message);
            return CouldNotRun;
        }
        catch (Exception problem)
        {
            problems.ShowError(problem.Message, problem.ToString());
            return CouldNotRun;
        }
    }

    /// <summary>Returns what the pilot asked for that can only be done when FlightGuide has stopped.</summary>
    private static AfterStop RunApp(AppFolders folders, DemoRoute? demoRoute, bool hasWindow)
    {
        StartChecks.IsUnzipped(EspeakFolder);
        StartChecks.CanWrite(folders);
        using var onlyOne = StartChecks.IsTheOnlyOne($"FlightGuide on port {PagePort}");
        using var running = StartApp(folders, demoRoute);
        if (hasWindow)
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new FlightGuideWindow(running.Control, $"http://127.0.0.1:{PagePort}/", folders.Writable(folders.Data)));
            running.Control.Stop();
        }

        running.Finished.GetAwaiter().GetResult();
        return new AfterStop(running.Removal.IsStarted, running.Releases.IsInstallAsked ? running.Releases.NewProgram : null);
    }

    /// <summary>Puts the parts together and starts them.</summary>
    private static RunningApp StartApp(AppFolders folders, DemoRoute? demoRoute)
    {
        // The files and the clock
        var clock = new SystemClock();
        JsonSettingsStore? settings = null;                  // the log asks the settings whether to write a file, and the settings write to the log
        var dataFiles = new DataFilesOnDisk(folders.Map, folders.Wikipedia, folders.Borders, folders.BordersBuilt);
        var header = new LogHeader(() => settings?.Current, dataFiles);
        var log = new ActivityLog(clock, new ConsoleAndFileLog(folders.Writable(folders.Data, "flightguide.log"), () => settings?.Current, header.Lines));
        settings = new JsonSettingsStore(folders.Writable(folders.Data), log.Write, log.Detail);
        LogCrashes(log);
        var secrets = new CredentialManagerSecrets();
        var catalog = FilterCatalogFile.Load();
        var choiceStore = new JsonActiveFiltersStore(folders.Writable(folders.Data, "filters.json"));
        var places = new SqlitePlaceStore(folders.Map, folders.Wikipedia, catalog);
        var toolUse = new JsonToolUseNotes(folders.Writable(folders.Data, "tools_seen.json"));
        var instructions = new InstructionsInTheExe();

        // The flight, the voice chat and the push-to-talk key
        var control = new AppStopper(log);
        var choices = new SelectedFilters(catalog, choiceStore);
        var heardStories = demoRoute is null ? "heard-stories.json" : "heard-stories-demo.json";         // you do not hear the stories of a demo flight
        var guide = new TourGuide(
            clock, settings, choices, places, new JsonRegionStore(folders.Borders), FameFile.Load(),
            new JsonHeardStoriesStore(folders.Writable(folders.Data, heardStories), log.Write), log);
        var lookAndFind = new LookAndFind(places, settings);
        var modelCatalog = new ModelsDevCatalog(WebClient, folders.Writable(folders.Data, "ai_models.json"), log.Write);
        _ = Task.Run(modelCatalog.Load);
        var editor = new SettingsEditor(settings, secrets, new ModelChoices(modelCatalog));
        var articles = new WikipediaArticles(folders.Writable(folders.Data, "articles"), clock, log: log);
        var facts = new PlaceFacts(guide, places, articles, settings, log, clock);
        var voice = new KokoroSharpSpeech(settings, log, clock, ModelsFolder(folders));
        var voiceChat = VoiceChatOf(folders, settings, secrets, guide, lookAndFind, editor, instructions, facts, voice, log, clock);
        var keyboard = new WindowsKeyboard();
        var quietKey = new QuietKey(settings, keyboard, voiceChat);
        var pushToTalk = new PushToTalk(settings, keyboard, new WindowsMicrophones(), new ConsoleBeeper(), voiceChat, log, clock);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => pushToTalk.Stop();
        var setup = new ClaudeDesktopSetup(instructions, folders.ClaudeToolsExe, () => settings.Current.PilotName);

        var releases = new GitHubReleases(WebClient, AppVersion.Number, UpdateFolder(folders));
        var appUpdate = new AppUpdate(releases, control, log);
        if (folders.IsPortable)
        {
            _ = Task.Run(() =>
            {
                FolderRemoval.Delete(UpdateFolder(folders));               // the files of the version before this one
                appUpdate.Check();
            });
        }

        var addons = new ToolbarAddons(CommunityFolders.OfThisPc(), log);
        var removal = new AppRemoval(addons, secrets, SettingsEditor.KeyNames, control, log, folders.IsPortable);

        // The page
        var page = new PageServer(
            guide,
            log,
            control,
            new FilterPicker(catalog, choiceStore, log, choices),
            editor,
            new DataJobs(new DataDownloads(WebClient, folders), dataFiles, articles, log),
            new ReadyToFlyChecks(guide, dataFiles, pushToTalk, toolUse, settings, secrets, voiceChat),
            setup,
            pushToTalk,
            quietKey,
            voiceChat,
            new Subtitles(voice, clock),
            addons,
            appUpdate,
            removal,
            facts,
            new DesktopTools(guide, lookAndFind, toolUse),
            folders.Writable(folders.Data, "tiles"),
            PagePort).Build();
        StartPage(page, log);
        page.Lifetime.ApplicationStopping.Register(control.Stop);          // Ctrl+C in a terminal (the host catches it) and Windows shutting down
        var simConnect = new MsfsFlightSource();
        IFlightSource source = demoRoute is null ? simConnect : new DemoFlight(demoRoute, clock);
        if (demoRoute is not null)
        {
            log.Write($"demo flight: {demoRoute.Name}, {demoRoute.SpeedKnots} kt");
        }

        var finished = RunLoopsAsync(
            new FlightLoop(new FlightWatcher(source, guide, log, clock), guide, log), new PushToTalkLoop(pushToTalk, quietKey, log), new StepLoop(voiceChat.Step),
            new StepLoop(facts.Step), control, page, log);
        return new RunningApp(control, removal, releases, finished, simConnect);
    }

    /// <summary>The guide in API mode: the AI you chose for the answers, Whisper for the ears and Kokoro for the voice.</summary>
    private static VoiceChat VoiceChatOf(
        AppFolders folders, ISettingsStore settings, ISecretStore secrets, ITourGuide guide, ILookAndFind lookAndFind, SettingsEditor editor,
        IInstructions instructions, PlaceFacts facts, ITextToSpeech voice, ActivityLog log, IClock clock)
    {
        var models = ModelsFolder(folders);
        var session = new VoiceChatStatus();
        var ears = new WhisperNetTranscriber(settings, log, models);
        var pronouncer = new EspeakPronouncer(EspeakFolder, log);
        var chatModels = new Dictionary<GuideAi, IChatModel>
        {
            [GuideAi.Claude] = new ClaudeChat(WebClient),
            [GuideAi.OpenAi] = new OpenAiChat(WebClient),
            [GuideAi.Gemini] = new GeminiChat(WebClient),
        };
        var toolbox = new ApiTools(lookAndFind, new SerperTransport(), secrets, guide, editor, log);
        var conversation = new ChatTurn(chatModels, secrets, toolbox, guide, voice, settings, instructions, log, clock, pronouncer, facts);
        var articleReader = new ArticleReader(conversation, guide, voice, pronouncer);
        return new VoiceChat(settings, secrets, guide, conversation, articleReader, ears, voice, new WindowsRecorder(log), session, log, clock);
    }

    private static string UpdateFolder(AppFolders folders) => folders.Writable(folders.Data, "update");

    private static string ModelsFolder(AppFolders folders) => folders.Writable(folders.Data, "models");

    private static void StartPage(WebApplication page, ActivityLog log)
    {
        try
        {
            page.StartAsync().GetAwaiter().GetResult();
            log.Write($"FlightGuide page: http://localhost:{PagePort}");
        }
        catch (IOException problem)
        {
            throw new CannotStartException($"Another program uses port {PagePort}, which FlightGuide needs. Close that program, or restart the PC.", problem);
        }
    }

    private static async Task RunLoopsAsync(
        FlightLoop flightLoop, PushToTalkLoop pushToTalkLoop, StepLoop voiceChatLoop, StepLoop placeFactsLoop, AppStopper control,
        WebApplication page, ActivityLog log)
    {
        await Task.WhenAll(
            LogWhenItStopsWorking("The flight loop", flightLoop.RunAsync(control.StopRequested), log),
            LogWhenItStopsWorking("The push-to-talk loop", pushToTalkLoop.RunAsync(control.StopRequested), log),
            LogWhenItStopsWorking("The voice chat loop", voiceChatLoop.RunAsync(control.StopRequested), log),
            LogWhenItStopsWorking("The Wikipedia texts loop", placeFactsLoop.RunAsync(control.StopRequested), log));
        await page.StopAsync();
    }

    /// <summary>Otherwise an error in one loop is only seen when FlightGuide stops: until then the others go on without it.</summary>
    private static async Task LogWhenItStopsWorking(string what, Task loop, ActivityLog log)
    {
        try
        {
            await loop;
        }
        catch (Exception problem)
        {
            log.Failure(what, problem);
            throw;
        }
    }

    private static void LogCrashes(ActivityLog log)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, crash) => log.Failure("FlightGuide", crash.ExceptionObject.ToString() ?? "");
        TaskScheduler.UnobservedTaskException += (_, crash) => log.Failure("Background work", crash.Exception);
        Application.ThreadException += (_, crash) =>
        {
            log.Failure("The window", crash.Exception);
            using var message = new ThreadExceptionDialog(crash.Exception);              // what Windows Forms shows by itself without this handler
            if (message.ShowDialog() == DialogResult.Abort)
            {
                Application.Exit();
            }
        };
    }

    /// <param name="Removal">The data folder must go.</param>
    /// <param name="NewProgram">The folder with the version to put in place, or null.</param>
    private sealed record AfterStop(bool Removal, string? NewProgram);

    private sealed record RunningApp(AppStopper Control, AppRemoval Removal, GitHubReleases Releases, Task Finished, IDisposable Sim) : IDisposable
    {
        public void Dispose() => Sim.Dispose();
    }
}
