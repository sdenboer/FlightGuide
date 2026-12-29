using System.Runtime.InteropServices;
using System.Text.Json;
using FlightGuide.Core.Services.App;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace FlightGuide.Desktop;

/// <summary>
/// The FlightGuide page in a window of its own, with a tray icon. Closing the window stops FlightGuide, like
/// "Stop FlightGuide" in the tray menu; minimising it keeps FlightGuide running.
/// A hidden or minimised window suspends the browser, so it costs nothing during a flight.
/// </summary>
internal sealed class FlightGuideWindow : Form
{
    private static readonly Size FirstSize = new(1280, 850);
    private static readonly Size SmallestSize = new(720, 560);

    private readonly AppStopper app;
    private readonly string pageUrl;
    private readonly string placementFile;
    private readonly WebView2 browser = new() { Dock = DockStyle.Fill };
    private readonly NotifyIcon tray = new();

    public FlightGuideWindow(AppStopper app, string pageUrl, string dataFolder)
    {
        this.app = app;
        this.pageUrl = pageUrl;
        placementFile = Path.Combine(dataFolder, "window.json");
        Text = "FlightGuide";
        Controls.Add(browser);
        SetIcons();
        BuildTray();
        RestorePlacement();

        app.StopRequested.Register(CloseWhenStopped);
        Load += async (_, _) => await ShowPageAsync(dataFolder);
        Resize += (_, _) => SuspendWhenNotShown();
        VisibleChanged += (_, _) => SuspendWhenNotShown();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SavePlacement();
        if (e.CloseReason == CloseReason.UserClosing && !app.StopRequested.IsCancellationRequested)
        {
            // Stop first (sim, voice, server); stopping closes the window for good.
            e.Cancel = true;
            app.Stop();
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            tray.Dispose();
            browser.Dispose();
        }

        base.Dispose(disposing);
    }

    private async Task ShowPageAsync(string dataFolder)
    {
        var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(dataFolder, "webview2"));
        await browser.EnsureCoreWebView2Async(environment);
#if !DEBUG
        // F12 and "Inspect" would open the browser's developer tools; only a debug build keeps them.
        browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
#endif
        // The page says whether it is dark, at the start and at every change.
        browser.CoreWebView2.WebMessageReceived += (_, message) => SetDarkTitleBar(dark: JsonSerializer.Deserialize<bool>(message.WebMessageAsJson));
        browser.CoreWebView2.Navigate(pageUrl);
    }

    /// <summary>The file has a picture for each size, so Windows gets the exact one instead of scaling another.</summary>
    private void SetIcons()
    {
        Icon = new Icon(typeof(FlightGuideWindow), "FlightGuide.ico");
        tray.Icon = new Icon(Icon, SystemInformation.SmallIconSize);
    }

    private void SetDarkTitleBar(bool dark)
    {
        const int UseImmersiveDarkMode = 20;
        var value = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(Handle, UseImmersiveDarkMode, ref value, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    private void BuildTray()
    {
        tray.Text = "FlightGuide";
        tray.ContextMenuStrip = new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("Open", null, (_, _) => ShowWindow());
        tray.ContextMenuStrip.Items.Add("Stop FlightGuide", null, (_, _) => app.Stop());
        tray.DoubleClick += (_, _) => ShowWindow();
        tray.Visible = true;
    }

    private void ShowWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    /// <summary>The window can be gone already, for example because Windows shuts down.</summary>
    private void CloseWhenStopped()
    {
        if (IsHandleCreated)
        {
            BeginInvoke(CloseForGood);
        }
    }

    private void CloseForGood()
    {
        tray.Visible = false;
        Close();
        Application.Exit();
    }

    /// <summary>The browser can only be suspended while it is not shown.</summary>
    private void SuspendWhenNotShown()
    {
        if (browser.CoreWebView2 is null)
        {
            return;
        }

        var isShown = Visible && WindowState != FormWindowState.Minimized;
        browser.Visible = isShown;
        if (isShown)
        {
            browser.CoreWebView2.Resume();
        }
        else
        {
            _ = browser.CoreWebView2.TrySuspendAsync();
        }
    }

    private void RestorePlacement()
    {
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = LogicalToDeviceUnits(SmallestSize);
        Size = FirstSizeOnScreen();
        try
        {
            var saved = JsonSerializer.Deserialize<Placement>(File.ReadAllText(placementFile));
            if (saved is not null && Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(saved.Bounds)))
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = saved.Bounds;
            }
        }
        catch (Exception problem) when (problem is IOException or JsonException)
        {
            // The first time, or an unreadable file: the window starts in the middle of the screen.
        }
    }

    /// <summary>With the scaling of Windows the first size can be larger than a small screen. The window opens on the screen with the mouse.</summary>
    private Size FirstSizeOnScreen()
    {
        var wanted = LogicalToDeviceUnits(FirstSize);
        var available = Screen.FromPoint(MousePosition).WorkingArea.Size;
        return new Size(Math.Min(wanted.Width, available.Width), Math.Min(wanted.Height, available.Height));
    }

    private void SavePlacement()
    {
        if (WindowState != FormWindowState.Normal)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(placementFile)!);
            File.WriteAllText(placementFile, JsonSerializer.Serialize(new Placement(Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height)));
        }
        catch (IOException)
        {
            // Not worth stopping for: the window just starts in the middle next time.
        }
    }

    private sealed record Placement(int X, int Y, int Width, int Height)
    {
        public Rectangle Bounds => new(X, Y, Width, Height);
    }
}
