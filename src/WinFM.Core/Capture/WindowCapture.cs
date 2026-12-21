namespace WinFM.Core.Capture;

public sealed class WindowCapture(ICaptureBackend backend, CaptureCache cache) : IWindowCapture
{
    public CaptureCache Cache => cache;

    public void Refresh(nint handle)
    {
        if (backend.IsMinimized(handle)) return;
        var live = backend.CaptureLive(handle);
        if (live is not null && !ImageAnalysis.IsBlank(live)) cache.Store(handle, live);
    }

    public CaptureResult Capture(nint handle)
    {
        if (!backend.IsMinimized(handle))
        {
            var live = backend.CaptureLive(handle);
            if (live is not null && !ImageAnalysis.IsBlank(live))
            {
                cache.Store(handle, live);
                return new CaptureResult(CaptureSource.Live, live);
            }
        }

        if (cache.TryGet(handle, out var cached))
            return new CaptureResult(CaptureSource.Cache, cached);

        var icon = backend.CaptureIcon(handle);
        return icon is null
            ? new CaptureResult(CaptureSource.None, null)
            : new CaptureResult(CaptureSource.Icon, icon);
    }
}
