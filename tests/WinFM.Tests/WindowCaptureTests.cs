using WinFM.Core.Capture;

namespace WinFM.Tests;

public class BlankDetectionTests
{
    private static CapturedImage Filled(int w, int h, byte b, byte g, byte r)
    {
        var px = new byte[w * h * 4];
        for (int i = 0; i < px.Length; i += 4) { px[i] = b; px[i + 1] = g; px[i + 2] = r; px[i + 3] = 255; }
        return new CapturedImage(w, h, px);
    }

    [Fact]
    public void AllBlack_IsBlank()
    {
        Assert.True(ImageAnalysis.IsBlank(Filled(100, 80, 0, 0, 0)));
    }

    [Fact]
    public void NearlyBlack_IsBlank()
    {
        Assert.True(ImageAnalysis.IsBlank(Filled(100, 80, 3, 5, 2)));
    }

    [Fact]
    public void AllWhite_IsNotBlank()
    {
        Assert.False(ImageAnalysis.IsBlank(Filled(100, 80, 255, 255, 255)));
    }

    [Fact]
    public void BlackWithSomeContent_IsNotBlank()
    {
        var img = Filled(100, 100, 0, 0, 0);
        for (int y = 40; y < 60; y++)
            for (int x = 0; x < 100; x++)
            {
                int o = (y * 100 + x) * 4;
                img.Pixels[o] = img.Pixels[o + 1] = img.Pixels[o + 2] = 200;
            }
        Assert.False(ImageAnalysis.IsBlank(img));
    }

    [Fact]
    public void EmptyImage_IsBlank()
    {
        Assert.True(ImageAnalysis.IsBlank(new CapturedImage(0, 0, [])));
    }
}

public class WindowCaptureChainTests
{
    private sealed class FakeBackend : ICaptureBackend
    {
        public CapturedImage? Live;
        public CapturedImage? Icon;
        public bool Minimized;
        public int LiveCalls;

        public bool IsMinimized(nint handle) => Minimized;
        public CapturedImage? CaptureLive(nint handle) { LiveCalls++; return Live; }
        public CapturedImage? CaptureIcon(nint handle) => Icon;
    }

    private static CapturedImage White() => new(2, 2, [.. Enumerable.Repeat((byte)255, 16)]);
    private static CapturedImage Black() => new(2, 2, [0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255]);

    [Fact]
    public void GoodLiveCapture_IsReturnedAndCached()
    {
        var backend = new FakeBackend { Live = White() };
        var cache = new CaptureCache();
        var capture = new WindowCapture(backend, cache);

        var r = capture.Capture(1);

        Assert.Equal(CaptureSource.Live, r.Source);
        Assert.Same(backend.Live, r.Image);
        Assert.True(cache.TryGet(1, out var cached));
        Assert.Same(backend.Live, cached);
    }

    [Fact]
    public void BlankLiveCapture_FallsBackToCache()
    {
        var cache = new CaptureCache();
        var old = White();
        cache.Store(1, old);
        var capture = new WindowCapture(new FakeBackend { Live = Black(), Icon = White() }, cache);

        var r = capture.Capture(1);

        Assert.Equal(CaptureSource.Cache, r.Source);
        Assert.Same(old, r.Image);
    }

    [Fact]
    public void BlankLiveCapture_DoesNotOverwriteCache()
    {
        var cache = new CaptureCache();
        var old = White();
        cache.Store(1, old);
        new WindowCapture(new FakeBackend { Live = Black() }, cache).Capture(1);

        Assert.True(cache.TryGet(1, out var cached));
        Assert.Same(old, cached);
    }

    [Fact]
    public void BlankLiveCaptureWithoutCache_FallsBackToIcon()
    {
        var icon = White();
        var r = new WindowCapture(new FakeBackend { Live = Black(), Icon = icon }, new CaptureCache()).Capture(1);

        Assert.Equal(CaptureSource.Icon, r.Source);
        Assert.Same(icon, r.Image);
    }

    [Fact]
    public void FailedLiveCapture_FallsBackToIcon()
    {
        var icon = White();
        var r = new WindowCapture(new FakeBackend { Live = null, Icon = icon }, new CaptureCache()).Capture(1);

        Assert.Equal(CaptureSource.Icon, r.Source);
    }

    [Fact]
    public void MinimizedWindow_SkipsLiveCaptureAndUsesCache()
    {
        var cache = new CaptureCache();
        var old = White();
        cache.Store(1, old);
        var backend = new FakeBackend { Live = White(), Minimized = true };

        var r = new WindowCapture(backend, cache).Capture(1);

        Assert.Equal(CaptureSource.Cache, r.Source);
        Assert.Equal(0, backend.LiveCalls);
    }

    [Fact]
    public void MinimizedWindowWithoutCache_UsesIcon()
    {
        var r = new WindowCapture(new FakeBackend { Minimized = true, Icon = White() }, new CaptureCache()).Capture(1);
        Assert.Equal(CaptureSource.Icon, r.Source);
    }

    [Fact]
    public void NothingAvailable_ReturnsNone()
    {
        var r = new WindowCapture(new FakeBackend(), new CaptureCache()).Capture(1);

        Assert.Equal(CaptureSource.None, r.Source);
        Assert.Null(r.Image);
    }

    [Fact]
    public void Cache_RemovesEntriesForClosedWindows()
    {
        var cache = new CaptureCache();
        cache.Store(1, White());
        cache.Store(2, White());

        cache.RetainOnly([2]);

        Assert.False(cache.TryGet(1, out _));
        Assert.True(cache.TryGet(2, out _));
    }
}
