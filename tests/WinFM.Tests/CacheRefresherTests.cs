using WinFM.Core.Capture;

namespace WinFM.Tests;

public class CacheRefresherTests
{
    private sealed class Backend : ICaptureBackend
    {
        public HashSet<nint> MinimizedHandles = [];
        public List<nint> Captured = [];
        public bool IsMinimized(nint handle) => MinimizedHandles.Contains(handle);
        public CapturedImage? CaptureLive(nint handle) { Captured.Add(handle); return new CapturedImage(1, 1, [255, 255, 255, 255]); }
        public CapturedImage? CaptureIcon(nint handle) => null;
    }

    [Fact]
    public void ForegroundChange_CapturesPreviousAndNewWindow()
    {
        var backend = new Backend();
        var cache = new CaptureCache();
        var refresher = new CacheRefresher(new WindowCapture(backend, cache), runSoon: a => a(), runLater: a => a());

        refresher.OnForegroundChanged(1);
        refresher.OnForegroundChanged(2);

        Assert.Equal([1, 1, 2], backend.Captured);
        Assert.True(cache.TryGet(1, out _));
        Assert.True(cache.TryGet(2, out _));
    }

    [Fact]
    public void MinimizedPreviousWindow_IsNotRecaptured()
    {
        var backend = new Backend();
        var refresher = new CacheRefresher(new WindowCapture(backend, new CaptureCache()), runSoon: a => a(), runLater: a => a());

        refresher.OnForegroundChanged(1);
        backend.MinimizedHandles.Add(1);
        refresher.OnForegroundChanged(2);

        Assert.Equal([1, 2], backend.Captured);
    }
}
