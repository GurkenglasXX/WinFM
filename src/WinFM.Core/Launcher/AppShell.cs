using System.Diagnostics;
using System.Runtime.InteropServices;
using WinFM.Core.Capture;

namespace WinFM.Core.Launcher;

public static class AppShell
{
    // explorer resolves the AppsFolder id for Win32 shortcuts, packaged apps and PWAs alike,
    // and starts the app unelevated with foreground rights.
    public static void Launch(AppEntry app) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"shell:AppsFolder\\{app.AppId}") { UseShellExecute = false })?.Dispose();

    public static CapturedImage? LoadIcon(AppEntry app, int size)
    {
        var iid = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName($"shell:AppsFolder\\{app.AppId}", 0, ref iid, out var factory) != 0) return null;
        try
        {
            if (factory.GetImage(new SIZE { cx = size, cy = size }, SIIGBF_BIGGERSIZEOK | SIIGBF_ICONONLY, out var hbm) != 0) return null;
            try { return ReadPixels(hbm); }
            finally { DeleteObject(hbm); }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    private static CapturedImage? ReadPixels(nint hbm)
    {
        if (GetObject(hbm, Marshal.SizeOf<BITMAP>(), out var bm) == 0) return null;
        var header = new BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = bm.bmWidth,
            biHeight = -bm.bmHeight,
            biPlanes = 1,
            biBitCount = 32,
        };
        var pixels = new byte[bm.bmWidth * bm.bmHeight * 4];
        nint dc = GetDC(0);
        try
        {
            if (GetDIBits(dc, hbm, 0, (uint)bm.bmHeight, pixels, ref header, 0) == 0) return null;
        }
        finally
        {
            ReleaseDC(0, dc);
        }
        return new CapturedImage(bm.bmWidth, bm.bmHeight, pixels);
    }

    private const int SIIGBF_BIGGERSIZEOK = 0x1;
    private const int SIIGBF_ICONONLY = 0x4;

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE { public int cx, cy; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAP
    {
        public int bmType, bmWidth, bmHeight, bmWidthBytes;
        public short bmPlanes, bmBitsPixel;
        public nint bmBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(SIZE size, int flags, out nint phbm);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int SHCreateItemFromParsingName(string path, nint pbc, ref Guid riid, out IShellItemImageFactory ppv);

    [DllImport("gdi32.dll")] private static extern int GetObject(nint h, int c, out BITMAP pv);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(nint hdc, nint hbm, uint start, uint lines, [Out] byte[] bits, ref BITMAPINFOHEADER bmi, uint usage);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint h);
    [DllImport("user32.dll")] private static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint hwnd, nint dc);
}
