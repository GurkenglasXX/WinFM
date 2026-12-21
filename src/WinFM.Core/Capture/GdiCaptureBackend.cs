using System.Runtime.InteropServices;
using WinFM.Core.Native;
using static WinFM.Core.Native.NativeMethods;

namespace WinFM.Core.Capture;

public sealed class GdiCaptureBackend : ICaptureBackend
{
    public int MaxEdge { get; init; } = 1200;
    public int IconSize { get; init; } = 96;

    public bool IsMinimized(nint handle) => IsIconic(handle);

    public CapturedImage? CaptureLive(nint handle)
    {
        if (!IsWindow(handle) || IsHungAppWindow(handle)) return null;
        if (!GetWindowRect(handle, out var wr)) return null;
        int w = wr.Right - wr.Left, h = wr.Bottom - wr.Top;
        if (w <= 0 || h <= 0) return null;

        // Unsichtbaren Schattenrand von Win10/11 abschneiden: PrintWindow liefert das Fenster-Rect inklusive Rand.
        var fr = GetFrameBounds(handle);
        int cx = Math.Clamp(fr.Left - wr.Left, 0, w - 1);
        int cy = Math.Clamp(fr.Top - wr.Top, 0, h - 1);
        int cw = Math.Clamp(fr.Right - fr.Left, 1, w - cx);
        int ch = Math.Clamp(fr.Bottom - fr.Top, 1, h - cy);

        double scale = Math.Min(1.0, (double)MaxEdge / Math.Max(cw, ch));
        int tw = Math.Max(1, (int)Math.Round(cw * scale));
        int th = Math.Max(1, (int)Math.Round(ch * scale));

        nint screen = GetDC(0);
        nint srcDc = CreateCompatibleDC(screen);
        nint dstDc = CreateCompatibleDC(screen);
        nint srcBmp = CreateDib(screen, w, h, out _);
        nint dstBmp = CreateDib(screen, tw, th, out nint dstBits);
        nint oldSrc = SelectObject(srcDc, srcBmp);
        nint oldDst = SelectObject(dstDc, dstBmp);
        try
        {
            if (srcBmp == 0 || dstBmp == 0) return null;
            if (!PrintWindow(handle, srcDc, PW_RENDERFULLCONTENT)) return null;

            SetStretchBltMode(dstDc, HALFTONE);
            SetBrushOrgEx(dstDc, 0, 0, 0);
            if (!StretchBlt(dstDc, 0, 0, tw, th, srcDc, cx, cy, cw, ch, SRCCOPY)) return null;

            var pixels = new byte[tw * th * 4];
            Marshal.Copy(dstBits, pixels, 0, pixels.Length);
            for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
            return new CapturedImage(tw, th, pixels);
        }
        finally
        {
            SelectObject(srcDc, oldSrc);
            SelectObject(dstDc, oldDst);
            if (srcBmp != 0) DeleteObject(srcBmp);
            if (dstBmp != 0) DeleteObject(dstBmp);
            DeleteDC(srcDc);
            DeleteDC(dstDc);
            ReleaseDC(0, screen);
        }
    }

    public CapturedImage? CaptureIcon(nint handle)
    {
        nint icon = FindIcon(handle);
        if (icon == 0) return null;

        nint screen = GetDC(0);
        nint dc = CreateCompatibleDC(screen);
        nint bmp = CreateDib(screen, IconSize, IconSize, out nint bits);
        nint old = SelectObject(dc, bmp);
        try
        {
            if (bmp == 0 || !DrawIconEx(dc, 0, 0, icon, IconSize, IconSize, 0, 0, DI_NORMAL)) return null;
            var pixels = new byte[IconSize * IconSize * 4];
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            FixAlphaOfLegacyIcon(pixels);
            return new CapturedImage(IconSize, IconSize, pixels);
        }
        finally
        {
            SelectObject(dc, old);
            if (bmp != 0) DeleteObject(bmp);
            DeleteDC(dc);
            ReleaseDC(0, screen);
        }
    }

    public static CapturedImage? CaptureScreen(WinFM.Core.Windows.WindowBounds area)
    {
        nint screen = GetDC(0);
        nint dc = CreateCompatibleDC(screen);
        nint bmp = CreateDib(screen, area.Width, area.Height, out nint bits);
        nint old = SelectObject(dc, bmp);
        try
        {
            if (bmp == 0 || !BitBlt(dc, 0, 0, area.Width, area.Height, screen, area.Left, area.Top, SRCCOPY)) return null;
            var pixels = new byte[area.Width * area.Height * 4];
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
            return new CapturedImage(area.Width, area.Height, pixels);
        }
        finally
        {
            SelectObject(dc, old);
            if (bmp != 0) DeleteObject(bmp);
            DeleteDC(dc);
            ReleaseDC(0, screen);
        }
    }

    private static nint FindIcon(nint handle)
    {
        foreach (var kind in new[] { ICON_BIG, ICON_SMALL2 })
        {
            if (SendMessageTimeout(handle, WM_GETICON, kind, 0, SMTO_ABORTIFHUNG, 100, out nint icon) != 0 && icon != 0)
                return icon;
        }
        return GetClassLongPtr(handle, GCLP_HICON);
    }

    private static void FixAlphaOfLegacyIcon(byte[] pixels)
    {
        for (int i = 3; i < pixels.Length; i += 4)
            if (pixels[i] != 0) return;
        for (int i = 3; i < pixels.Length; i += 4)
            if (pixels[i - 1] != 0 || pixels[i - 2] != 0 || pixels[i - 3] != 0) pixels[i] = 255;
    }

    private static nint CreateDib(nint dc, int w, int h, out nint bits)
    {
        var bmi = new BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = w,
            biHeight = -h,
            biPlanes = 1,
            biBitCount = 32,
        };
        return NativeMethods.CreateDIBSection(dc, bmi, 0, out bits, 0, 0);
    }
}
