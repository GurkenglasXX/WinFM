using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using WinFM.App.Overlay;
using WinFM.App.Tray;
using WinFM.Core;
using WinFM.Core.Capture;
using WinFM.Core.Hotkeys;
using WinFM.Core.Launcher;
using WinFM.Core.Logging;
using WinFM.Core.Settings;
using WinFM.Core.Windows;

namespace WinFM.App;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstance;
    private HwndSource? _messageWindow;
    private RegisterHotkeyService? _hotkey;
    private TrayIcon? _tray;
    private ForegroundTracker? _foreground;
    private OverlayWindow? _overlay;

    internal WindowCapture Capture { get; } = new(new GdiCaptureBackend(), new CaptureCache());

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(true, @"Local\WinFM.SingleInstance", out bool created);
        if (!created)
        {
            Log.Info("Zweite Instanz – beende.");
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) => Log.Error("Unbehandelte Ausnahme", args.Exception);

        var options = StartupOptions.Parse(e.Args);
        Log.Info($"Start, PID {Environment.ProcessId}, Args: {string.Join(' ', e.Args)}");

        // WindowStyle = 0: Der Standard enthält WS_VISIBLE, dann übernimmt das Nachrichtenfenster beim Start den Vordergrund.
        _messageWindow = new HwndSource(new HwndSourceParameters("WinFM.Messages") { ParentWindow = new nint(-3), WindowStyle = 0 });
        _messageWindow.AddHook(WndProc);

        _hotkey = new RegisterHotkeyService(_messageWindow.Handle,
            RegisterHotkeyService.MOD_CONTROL | RegisterHotkeyService.MOD_ALT, RegisterHotkeyService.VK_SPACE);
        _hotkey.Pressed += (_, _) => OnHotkey();
        if (_hotkey.Register())
            Log.Info("Hotkey Strg+Alt+Leertaste registriert.");
        else
            Log.Error("Hotkey Strg+Alt+Leertaste konnte nicht registriert werden (bereits belegt?).");

        var refresher = new CacheRefresher(Capture,
            runSoon: a => Task.Run(a),
            runLater: a => Task.Delay(400).ContinueWith(_ => a(), TaskScheduler.Default));
        _foreground = new ForegroundTracker();
        _foreground.ForegroundChanged += refresher.OnForegroundChanged;

        var apps = new AppIndex(new ShellAppsFolderSource());
        Task.Run(apps.Reload).ContinueWith(t => Log.Error("App-Liste laden fehlgeschlagen", t.Exception), TaskContinuationOptions.OnlyOnFaulted);
        var settings = new SettingsStore(SettingsStore.DefaultPath).Load();
        if (!Enum.TryParse<System.Windows.Input.Key>(settings.LauncherKey, ignoreCase: true, out var launcherKey))
        {
            Log.Error($"Unbekannte LauncherKey \"{settings.LauncherKey}\" in den Einstellungen, nehme Down.");
            launcherKey = System.Windows.Input.Key.Down;
        }
        _overlay = new OverlayWindow(new WindowEnumerator(), Capture, new WindowActivator(new NativeActivationBackend()), apps, launcherKey);
        _tray = new TrayIcon(ShowOverview, Shutdown);

        if (options.ExitAfter is { } exitAfter)
        {
            var timer = new DispatcherTimer { Interval = exitAfter };
            timer.Tick += (_, _) => { Log.Info("--exit-after erreicht."); Shutdown(); };
            timer.Start();
        }

        if (options.ShowOnStart) ShowOverview();
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (_hotkey?.ProcessMessage(msg, wParam) == true) handled = true;
        return 0;
    }

    private void OnHotkey()
    {
        Log.Info("Hotkey gedrückt.");
        ShowOverview();
    }

    private void ShowOverview() => _overlay?.ShowOverview();

    protected override void OnExit(ExitEventArgs e)
    {
        _foreground?.Dispose();
        _hotkey?.Dispose();
        _messageWindow?.Dispose();
        _tray?.Dispose();
        if (_singleInstance is not null)
        {
            Log.Info("Beendet.");
            _singleInstance.ReleaseMutex();
            _singleInstance.Dispose();
        }
        base.OnExit(e);
    }
}
