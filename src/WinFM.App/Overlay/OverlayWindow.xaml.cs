using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinFM.Core.Capture;
using WinFM.Core.Desktops;
using WinFM.Core.Launcher;
using WinFM.Core.Logging;
using WinFM.Core.Overview;
using WinFM.Core.Windows;

namespace WinFM.App.Overlay;

internal partial class OverlayWindow : Window
{
    private const double TileAspect = 1.45;

    private readonly OverlayViewModel _vm;
    private readonly WindowEnumerator _enumerator;
    private readonly WindowCapture _capture;
    private readonly IWindowActivator _activator;
    private readonly AppIndex _apps;
    private readonly Dictionary<string, ImageSource> _appIcons = [];
    private Key _launcherKey;
    private CancellationTokenSource? _loading;
    private IVirtualDesktopService? _desktops;
    private WindowBounds _monitor;
    private Point? _dragStart;

    public OverlayWindow(WindowEnumerator enumerator, WindowCapture capture, IWindowActivator activator, AppIndex apps, Key launcherKey)
    {
        _enumerator = enumerator;
        _capture = capture;
        _activator = activator;
        _apps = apps;
        _vm = new OverlayViewModel(query => _apps.Search(query));
        InitializeComponent();
        DataContext = _vm;
        SetLauncherKey(launcherKey);
        _vm.Visible.CollectionChanged += OnVisibleChanged;
        _vm.SingleHitFound += ActivateTile;
        TileList.SizeChanged += (_, _) => UpdateColumns();
        SearchBox.TextChanged += (_, _) =>
            Placeholder.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        PreviewKeyDown += OnPreviewKeyDown;
        Deactivated += (_, _) => Dismiss();
    }

    public void ShowOverview()
    {
        if (IsVisible)
        {
            Dismiss();
            return;
        }

        Task.Run(_apps.Reload).ContinueWith(t => Log.Error("App-Liste neu laden fehlgeschlagen", t.Exception),
            TaskContinuationOptions.OnlyOnFaulted);

        var windows = _enumerator.GetSwitchableWindows();
        _capture.Cache.RetainOnly(windows.Select(w => w.Handle));
        _monitor = Monitors.UnderCursor();
        _vm.Load(windows, GetDesktops(), _monitor);
        foreach (var tile in _vm.All)
            if (_capture.Cache.TryGet(tile.Window!.Handle, out var cached))
                tile.Preview = ToBitmap(cached);

        PlaceOnMonitor();
        Show();
        WindowState = WindowState.Maximized;
        // Opened from the keyboard hook, WinFM has no foreground right (unlike WM_HOTKEY), so plain Activate() fails silently.
        var method = _activator.Activate(new WindowInteropHelper(this).Handle);
        Activate();
        SearchBox.Focus();
        Log.Info($"Übersicht geöffnet, {windows.Count} Fenster ({method}).");
        StartLoadingPreviews();
    }

    private void StartLoadingPreviews()
    {
        _loading?.Cancel();
        _loading = new CancellationTokenSource();
        _ = LoadPreviewsAsync(_vm.All.ToList(), _loading.Token);
    }

    private void PlaceOnMonitor()
    {
        // Erst normal auf den Zielmonitor setzen, dann maximieren: so übernimmt Windows Monitorwahl und DPI.
        // Den Normal-Zustand setzt Dismiss vor dem Verstecken, weil WPF WindowState bei versteckten Fenstern nicht an Win32 weitergibt.
        var helper = new WindowInteropHelper(this);
        helper.EnsureHandle();
        Monitors.MoveWindow(helper.Handle, _monitor.Left + 50, _monitor.Top + 50, 400, 300);
    }

    private async Task LoadPreviewsAsync(List<Tile> tiles, CancellationToken ct)
    {
        var options = new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct };
        try
        {
            await Parallel.ForEachAsync(tiles, options, async (tile, token) =>
            {
                var result = _capture.Capture(tile.Window!.Handle);
                if (result.Image is null || result.Source == CaptureSource.Cache && tile.Preview is not null) return;
                var bmp = ToBitmap(result.Image);
                bool isIcon = result.Source == CaptureSource.Icon;
                await Dispatcher.InvokeAsync(() => { tile.PreviewIsIcon = isIcon; tile.Preview = bmp; }, System.Windows.Threading.DispatcherPriority.Normal, token);
            });
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Log.Error("Vorschauen laden fehlgeschlagen", ex);
        }
    }

    private static BitmapSource ToBitmap(CapturedImage img)
    {
        var bmp = BitmapSource.Create(img.Width, img.Height, 96, 96, PixelFormats.Pbgra32, null, img.Pixels, img.Stride);
        bmp.Freeze();
        return bmp;
    }

    private void OnVisibleChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        UpdateColumns();
        EmptyHint.Visibility = _vm.Visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (e.Action == NotifyCollectionChangedAction.Add)
            foreach (Tile tile in e.NewItems!)
                if (tile.App is { } app) LoadAppIcon(tile, app);
    }

    private void LoadAppIcon(Tile tile, AppEntry app)
    {
        if (_appIcons.TryGetValue(app.AppId, out var cached))
        {
            tile.Preview = cached;
            return;
        }
        Task.Run(() => AppShell.LoadIcon(app, 128)).ContinueWith(t =>
        {
            if (t.IsFaulted) { Log.Error($"Icon für \"{app.Name}\" nicht ladbar", t.Exception); return; }
            if (t.Result is not { } img) return;
            var bmp = ToBitmap(img);
            _appIcons[app.AppId] = bmp;
            tile.Preview = bmp;
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private void UpdateColumns()
    {
        if (TileList.ActualWidth <= 0) return;
        _vm.Columns = GridLayout.Columns(_vm.Visible.Count, TileList.ActualWidth, TileList.ActualHeight, TileAspect);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox { DataContext: DesktopTile desktop })
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            EndRename(desktop, save: e.Key == Key.Enter);
            SearchBox.Focus();
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Left or Key.Right or Key.Up or Key.Down:
                // At the edge of the grid an arrow cannot move: the launcher key then switches to apps, Up switches back.
                if (!_vm.Move(Direction(e.Key)))
                {
                    if (e.Key == _launcherKey) _vm.EnterAppMode();
                    else if (e.Key == Key.Up) _vm.LeaveAppMode();
                }
                break;
            case var k when k == _launcherKey:
                _vm.EnterAppMode();
                break;
            case Key.Enter:
                if (_vm.Selected is { } tile) ActivateTile(tile);
                break;
            case Key.Escape:
                if (_vm.Query.Length > 0) _vm.Query = string.Empty;
                else Dismiss();
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    public bool OpenSingleHit
    {
        set => _vm.OpenSingleHit = value;
    }

    public IVirtualDesktopService? VirtualDesktops
    {
        set
        {
            _desktops?.Dispose();
            _desktops = value;
            _enumerator.IncludeOtherDesktops = value is not null;
        }
    }

    private IReadOnlyList<DesktopInfo> GetDesktops()
    {
        IReadOnlyList<DesktopInfo> result = [];
        ChangeDesktops("lesen", d => result = d.GetDesktops());
        return result;
    }

    private bool ChangeDesktops(string what, Action<IVirtualDesktopService> action)
    {
        if (_desktops is null) return false;
        try
        {
            action(_desktops);
            return true;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            Log.Error($"Virtuelle Desktops: {what} fehlgeschlagen", ex);
            return false;
        }
    }

    private void RefreshOverview()
    {
        if (!IsVisible) return;
        _vm.Refresh(_enumerator.GetSwitchableWindows(), GetDesktops(), _monitor);
        StartLoadingPreviews();
    }

    private void Desktop_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: DesktopTile desktop }) return;
        e.Handled = true;
        if (desktop.IsEditing) return;
        if (!desktop.IsCurrent && ChangeDesktops("wechseln", d => d.Switch(desktop.Id)))
        {
            // Hiding the overlay would activate the previous window, and Windows would jump back to that window's desktop.
            var method = _activator.Activate(desktop.TopWindow ?? WindowCommands.ShellWindow);
            Log.Info($"Desktop gewechselt: \"{desktop.Name}\" ({method})");
        }
        Dismiss();
    }

    private void DesktopName_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: DesktopTile desktop }) return;
        e.Handled = true;
        desktop.IsEditing = true;
    }

    private void DesktopNameBox_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox { IsVisible: true } box) return;
        box.Focus();
        box.SelectAll();
    }

    private void DesktopNameBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: DesktopTile desktop }) EndRename(desktop, save: true);
    }

    private void EndRename(DesktopTile desktop, bool save)
    {
        if (!desktop.IsEditing) return;
        desktop.IsEditing = false;
        string name = desktop.EditName.Trim();
        if (save && name != desktop.Name && ChangeDesktops("umbenennen", d => d.Rename(desktop.Id, name)))
            Log.Info($"Desktop umbenannt: \"{desktop.Name}\" in \"{name}\"");
        // Refreshing removes the text box whose event may still be running.
        Dispatcher.BeginInvoke(RefreshOverview);
    }

    private void AddDesktop_Click(object sender, RoutedEventArgs e)
    {
        if (ChangeDesktops("anlegen", d => d.Create())) Log.Info("Desktop angelegt.");
        RefreshOverview();
    }

    private void RemoveDesktop_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not FrameworkElement { DataContext: DesktopTile desktop }) return;
        if (ChangeDesktops("entfernen", d => d.Remove(desktop.Id))) Log.Info($"Desktop entfernt: \"{desktop.Name}\"");
        RefreshOverview();
    }

    private void Desktop_DragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        bool accepts = DropData(sender, e) is not null;
        e.Effects = accepts ? DragDropEffects.Move : DragDropEffects.None;
        if (accepts) ((DesktopTile)((FrameworkElement)sender).DataContext).IsDropTarget = true;
    }

    private void Desktop_DragLeave(object sender, DragEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: DesktopTile desktop }) desktop.IsDropTarget = false;
    }

    private void Desktop_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (DropData(sender, e) is not var (tile, desktop)) return;
        desktop.IsDropTarget = false;
        if (ChangeDesktops("Fenster verschieben", d => d.MoveWindow(tile.Window!.Handle, desktop.Id)))
            Log.Info($"Verschoben 0x{tile.Window!.Handle:X} \"{tile.Title}\" nach \"{desktop.Name}\"");
        // Refreshing rebuilds the tile the drag started from, so let DoDragDrop return first.
        Dispatcher.BeginInvoke(RefreshOverview);
    }

    private static (Tile Tile, DesktopTile Desktop)? DropData(object sender, DragEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: DesktopTile desktop }) return null;
        if (e.Data.GetData(typeof(Tile)) is not Tile { Window: { } window } tile) return null;
        bool alreadyThere = window.OnOtherDesktop ? window.DesktopId == desktop.Id : desktop.IsCurrent;
        return alreadyThere ? null : (tile, desktop);
    }

    private void Tile_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => _dragStart = e.GetPosition(this);

    private void Tile_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is not { } start || e.LeftButton != MouseButtonState.Pressed || _vm.Desktops.Count < 2) return;
        if (sender is not FrameworkElement { DataContext: Tile { IsWindow: true } tile } element) return;
        var moved = e.GetPosition(this) - start;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        _dragStart = null;
        DragDrop.DoDragDrop(element, new DataObject(typeof(Tile), tile), DragDropEffects.Move);
    }

    public void SetLauncherKey(Key key)
    {
        _launcherKey = key;
        string appsHint = IsArrow(key) ? $"{KeyName(key)} am Rand: Apps" : $"{KeyName(key)}: Apps";
        Footer.Text = $"Pfeiltasten: auswählen · Enter: wechseln / starten · {appsHint} · Esc: Filter leeren / schließen";
    }

    private static bool IsArrow(Key key) => key is Key.Left or Key.Right or Key.Up or Key.Down;

    private static NavDirection Direction(Key key) => key switch
    {
        Key.Left => NavDirection.Left,
        Key.Right => NavDirection.Right,
        Key.Up => NavDirection.Up,
        _ => NavDirection.Down,
    };

    private static string KeyName(Key key) => key switch
    {
        Key.Down => "↓",
        Key.Up => "↑",
        Key.Left => "←",
        Key.Right => "→",
        _ => key.ToString(),
    };

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not FrameworkElement { DataContext: Tile { Window: { } window } tile }) return;

        if (!WindowCommands.RequestClose(window.Handle))
        {
            Log.Error($"Schließen fehlgeschlagen: 0x{window.Handle:X} \"{tile.Title}\"");
            return;
        }
        Log.Info($"Schließen angefordert: 0x{window.Handle:X} \"{tile.Title}\"");

        // The app may ask to save first; only drop the tile once the window is really gone.
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        var deadline = DateTime.Now.AddSeconds(3);
        timer.Tick += (_, _) =>
        {
            if (!WindowCommands.Exists(window.Handle)) _vm.Remove(tile);
            else if (DateTime.Now < deadline) return;
            timer.Stop();
        };
        timer.Start();
    }

    private void Tile_MouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Tile tile }) _vm.Select(tile);
    }

    private void Tile_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Tile tile })
        {
            ActivateTile(tile);
            e.Handled = true;
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!e.Handled) Dismiss();
    }

    private void ActivateTile(Tile tile)
    {
        if (tile.App is { } app)
        {
            Dismiss();
            try
            {
                AppShell.Launch(app);
                Log.Info($"Gestartet \"{app.Name}\" ({app.AppId})");
            }
            catch (Exception ex)
            {
                Log.Error($"Start fehlgeschlagen: \"{app.Name}\" ({app.AppId})", ex);
            }
            return;
        }

        // Activate before hiding: while the overlay is in front, WinFM may still set the foreground window.
        var method = _activator.Activate(tile.Window!.Handle);
        Dismiss();
        if (method == ActivationMethod.Failed)
            Log.Error($"Aktivierung fehlgeschlagen: 0x{tile.Window.Handle:X} \"{tile.Title}\"");
        else
            Log.Info($"Aktiviert 0x{tile.Window.Handle:X} \"{tile.Title}\" ({method})");
    }

    private void Dismiss()
    {
        if (!IsVisible) return;
        _loading?.Cancel();
        WindowState = WindowState.Normal;
        Hide();
    }

}
