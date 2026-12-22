using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using WinFM.App.Overlay;
using WinFM.App.SettingsUi;
using WinFM.App.Tray;
using WinFM.Core;
using WinFM.Core.Capture;
using WinFM.Core.Desktops;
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
    private IHotkeyService? _hotkey;
    private TrayIcon? _tray;
    private ForegroundTracker? _foreground;
    private OverlayWindow? _overlay;
    private SettingsWindow? _settingsWindow;
    private DispatcherTimer? _hotkeyRetry;
    private readonly SettingsStore _settingsStore = new(SettingsStore.DefaultPath);
    private AppSettings _settings = new();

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
        Log.Info($"Start {TrayIcon.AppName}, PID {Environment.ProcessId}, Args: {string.Join(' ', e.Args)}");

        // WindowStyle = 0: Der Standard enthält WS_VISIBLE, dann übernimmt das Nachrichtenfenster beim Start den Vordergrund.
        _messageWindow = new HwndSource(new HwndSourceParameters("WinFM.Messages") { ParentWindow = new nint(-3), WindowStyle = 0 });
        _messageWindow.AddHook(WndProc);

        _settings = _settingsStore.Load();
        _tray = new TrayIcon(ShowOverview, ShowSettings, Shutdown);
        SetUpHotkey(_settings.Hotkey);

        var refresher = new CacheRefresher(Capture,
            runSoon: a => Task.Run(a),
            runLater: a => Task.Delay(400).ContinueWith(_ => a(), TaskScheduler.Default));
        _foreground = new ForegroundTracker();
        _foreground.ForegroundChanged += refresher.OnForegroundChanged;

        var apps = new AppIndex(new ShellAppsFolderSource());
        Task.Run(apps.Reload).ContinueWith(t => Log.Error("App-Liste laden fehlgeschlagen", t.Exception), TaskContinuationOptions.OnlyOnFaulted);
        _overlay = new OverlayWindow(new WindowEnumerator(), Capture, new WindowActivator(new NativeActivationBackend()), apps, ParseLauncherKey(_settings.LauncherKey))
        {
            OpenSingleHit = _settings.OpenSingleHit,
        };
        SetUpVirtualDesktops();

        if (options.ExitAfter is { } exitAfter)
        {
            var timer = new DispatcherTimer { Interval = exitAfter };
            timer.Tick += (_, _) => { Log.Info("--exit-after erreicht."); Shutdown(); };
            timer.Start();
        }

        if (options.ShowOnStart) ShowOverview();
        if (options.SettingsOnStart) ShowSettings();
    }

    private static System.Windows.Input.Key ParseLauncherKey(string text)
    {
        if (Enum.TryParse<System.Windows.Input.Key>(text, ignoreCase: true, out var key)) return key;
        Log.Error($"Unbekannte LauncherKey \"{text}\" in den Einstellungen, nehme Down.");
        return System.Windows.Input.Key.Down;
    }

    private void ShowSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        // While recording, the current hotkey must not open the overview or swallow keys.
        StopHotkey();
        _settingsWindow = new SettingsWindow(_settings, new Autostart(), Environment.ProcessPath!);
        _settingsWindow.Closed += (_, _) =>
        {
            if (_settingsWindow.Result is { } result)
            {
                _settings = result;
                _settingsStore.Save(result);
                if (_overlay is not null)
                {
                    _overlay.SetLauncherKey(ParseLauncherKey(result.LauncherKey));
                    _overlay.OpenSingleHit = result.OpenSingleHit;
                    SetUpVirtualDesktops();
                }
                Log.Info($"Einstellungen gespeichert: Hotkey {result.Hotkey}, LauncherKey {result.LauncherKey}.");
            }
            _settingsWindow = null;
            SetUpHotkey(_settings.Hotkey);
        };
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void SetUpVirtualDesktops()
    {
        _overlay!.VirtualDesktops = null;
        if (!_settings.VirtualDesktops) return;

        var service = ShellVirtualDesktopService.TryCreate(out var problem);
        _overlay.VirtualDesktops = service;
        if (service is not null)
        {
            Log.Info("Virtuelle Desktops aktiv.");
            return;
        }
        Log.Error($"Virtuelle Desktops nicht verfügbar: {problem}");
        _tray!.Notify("WinFM", "Virtuelle Desktops werden mit dieser Windows-Version nicht unterstützt. Alles andere funktioniert weiter.");
    }

    private void StopHotkey()
    {
        _hotkeyRetry?.Stop();
        _hotkeyRetry = null;
        _hotkey?.Dispose();
        _hotkey = null;
    }

    private void SetUpHotkey(string text)
    {
        if (!HotkeyGesture.TryParse(text, out var gesture))
        {
            Log.Error($"Unbekannter Hotkey \"{text}\" in den Einstellungen, nehme {HotkeyGesture.Default.Display}.");
            gesture = HotkeyGesture.Default;
        }

        if (gesture.NeedsHook)
        {
            var hook = new LowLevelHookHotkeyService(gesture);
            hook.Pressed += (_, _) => Dispatcher.BeginInvoke(OnHotkey);
            _hotkey = hook;
            if (hook.Register())
                HotkeyReady(gesture, "Tastatur-Hook");
            else
                Log.Error($"Tastatur-Hook für {gesture.Display} konnte nicht installiert werden.");
            return;
        }

        var registered = new RegisterHotkeyService(_messageWindow!.Handle, (uint)gesture.Modifiers, gesture.Vk);
        registered.Pressed += (_, _) => OnHotkey();
        _hotkey = registered;
        if (registered.Register())
        {
            HotkeyReady(gesture, "RegisterHotKey");
            return;
        }

        // Another program holds the combination. Registering again triggers nothing; it simply succeeds once the combination is free.
        Log.Error($"Hotkey {gesture.Display} ist belegt, versuche es alle 5 s erneut.");
        _tray!.SetStatus($"{gesture.Display} ist belegt, warte …");
        _tray.Notify("WinFM", $"{gesture.Display} ist von einem anderen Programm belegt. WinFM versucht es weiter.");
        _hotkeyRetry = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _hotkeyRetry.Tick += (_, _) =>
        {
            if (!registered.Register()) return;
            _hotkeyRetry?.Stop();
            _hotkeyRetry = null;
            HotkeyReady(gesture, "RegisterHotKey, nach erneutem Versuch");
        };
        _hotkeyRetry.Start();
    }

    private void HotkeyReady(HotkeyGesture gesture, string via)
    {
        Log.Info($"Hotkey {gesture.Display} registriert ({via}).");
        _tray!.SetStatus(gesture.Display);
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (_hotkey is RegisterHotkeyService registered && registered.ProcessMessage(msg, wParam)) handled = true;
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
