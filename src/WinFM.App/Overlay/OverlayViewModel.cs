using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using WinFM.Core.Launcher;
using WinFM.Core.Overview;
using WinFM.Core.Windows;

namespace WinFM.App.Overlay;

internal abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Raise(name);
    }

    protected void Raise(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

internal sealed class Tile : Observable
{
    private ImageSource? _preview;
    private bool _isSelected;
    private bool _previewIsIcon;

    public Tile(WindowInfo window)
    {
        Window = window;
        Title = window.Title;
    }

    public Tile(AppEntry app)
    {
        App = app;
        Title = app.Name;
        _previewIsIcon = true;
    }

    // Exactly one of Window and App is set.
    public WindowInfo? Window { get; }
    public AppEntry? App { get; }
    public string Title { get; }

    public ImageSource? Preview
    {
        get => _preview;
        set => Set(ref _preview, value);
    }

    public bool PreviewIsIcon
    {
        get => _previewIsIcon;
        set => Set(ref _previewIsIcon, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }
}

internal sealed class OverlayViewModel(Func<string, IReadOnlyList<AppEntry>> searchApps) : Observable
{
    private bool _showingApps;
    private List<Tile> _all = [];
    private string _query = string.Empty;
    private int _columns = 1;
    private int _selectedIndex = -1;

    public ObservableCollection<Tile> Visible { get; } = [];

    public string Query
    {
        get => _query;
        set
        {
            Set(ref _query, value);
            ApplyFilter();
        }
    }

    public int Columns
    {
        get => _columns;
        set => Set(ref _columns, value);
    }

    public bool ShowingApps
    {
        get => _showingApps;
        private set => Set(ref _showingApps, value);
    }

    public Tile? Selected => _selectedIndex >= 0 && _selectedIndex < Visible.Count ? Visible[_selectedIndex] : null;

    public IReadOnlyList<Tile> All => _all;

    public void Load(IEnumerable<WindowInfo> windows)
    {
        _all = windows.Select(w => new Tile(w)).ToList();
        _query = string.Empty;
        Raise(nameof(Query));
        ApplyFilter();
        // Wie Alt+Tab: das zuletzt aktive Fenster vor dem aktuellen vorauswählen.
        Select(Visible.Count > 1 ? 1 : 0);
    }

    public void Move(NavDirection direction) =>
        Select(GridNavigation.Move(_selectedIndex, direction, Visible.Count, Columns));

    public void Select(Tile tile) => Select(Visible.IndexOf(tile));

    private void Select(int index)
    {
        if (Selected is { } old) old.IsSelected = false;
        _selectedIndex = Visible.Count == 0 ? -1 : Math.Clamp(index, 0, Visible.Count - 1);
        if (Selected is { } now) now.IsSelected = true;
    }

    private void ApplyFilter()
    {
        if (Selected is { } old) old.IsSelected = false;
        Visible.Clear();
        var ranked = _all
            .Select(t => (Tile: t, Score: WindowQuery.Score(t.Window!, _query)))
            .Where(x => x.Score is not null)
            .OrderBy(x => x.Score);
        foreach (var (t, _) in ranked)
            Visible.Add(t);

        var apps = Visible.Count == 0 ? searchApps(_query) : [];
        foreach (var app in apps)
            Visible.Add(new Tile(app));
        ShowingApps = apps.Count > 0;
        _selectedIndex = -1;
        Select(0);
    }

}
