namespace WinFM.Core.Capture;

public sealed class CacheRefresher(WindowCapture capture, Action<Action> runSoon, Action<Action> runLater)
{
    private nint _current;

    public void OnForegroundChanged(nint newForeground)
    {
        nint previous = _current;
        _current = newForeground;
        if (previous != 0 && previous != newForeground)
            runSoon(() => capture.Refresh(previous));
        if (newForeground != 0)
            runLater(() => capture.Refresh(newForeground));
    }
}
