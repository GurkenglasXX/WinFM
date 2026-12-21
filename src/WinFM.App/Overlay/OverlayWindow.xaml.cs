using System.Collections.Specialized;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinFM.Core.Capture;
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
    private CancellationTokenSource? _loading;

    public OverlayWindow(WindowEnumerator enumerator, WindowCapture capture, IWindowActivator activator, AppIndex apps)
    {
        _enumerator = enumerator;
        _capture = capture;
        _activator = activator;
        _apps = apps;
        _vm = new OverlayViewModel(query => _apps.Search(query));
        InitializeComponent();
        DataContext = _vm;
        _vm.Visible.CollectionChanged += OnVisibleChanged;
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
        _vm.Load(windows);
        foreach (var tile in _vm.All)
            if (_capture.Cache.TryGet(tile.Window!.Handle, out var cached))
                tile.Preview = ToBitmap(cached);

        PlaceOnMonitorUnderCursor();
        Show();
        WindowState = WindowState.Maximized;
        Activate();
        SearchBox.Focus();
        Log.Info($"Übersicht geöffnet, {windows.Count} Fenster.");

        _loading?.Cancel();
        _loading = new CancellationTokenSource();
        _ = LoadPreviewsAsync(_vm.All.ToList(), _loading.Token);
    }

    private void PlaceOnMonitorUnderCursor()
    {
        // Erst normal auf den Zielmonitor setzen, dann maximieren: so übernimmt Windows Monitorwahl und DPI.
        // Den Normal-Zustand setzt Dismiss vor dem Verstecken, weil WPF WindowState bei versteckten Fenstern nicht an Win32 weitergibt.
        var mon = Monitors.UnderCursor();
        var helper = new WindowInteropHelper(this);
        helper.EnsureHandle();
        Monitors.MoveWindow(helper.Handle, mon.Left + 50, mon.Top + 50, 400, 300);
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
        switch (e.Key)
        {
            case Key.Left: _vm.Move(NavDirection.Left); break;
            case Key.Right: _vm.Move(NavDirection.Right); break;
            case Key.Up: _vm.Move(NavDirection.Up); break;
            case Key.Down: _vm.Move(NavDirection.Down); break;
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
