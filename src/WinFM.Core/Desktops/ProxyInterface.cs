using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WinFM.Core.Desktops;

internal static partial class ProxyInterface
{
    // Number of methods the installed Windows build has for this interface, read from its registered proxy DLL.
    public static unsafe int? MethodCount(Guid iid)
    {
        if (CoGetPSClsid(in iid, out var clsid) != 0) return null;
        using var key = Registry.ClassesRoot.OpenSubKey($@"CLSID\{clsid:B}\InprocServer32");
        if (key?.GetValue(null) is not string path) return null;
        if (!NativeLibrary.TryLoad(Environment.ExpandEnvironmentVariables(path), out nint module)) return null;
        try
        {
            byte* image = (byte*)module;
            int peHeader = *(int*)(image + 0x3C);
            int sizeOfImage = *(int*)(image + peHeader + 0x50);
            return StubHeaderScanner.FindMethodCount(new ReadOnlySpan<byte>(image, sizeOfImage), (ulong)module, iid);
        }
        finally
        {
            NativeLibrary.Free(module);
        }
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoGetPSClsid(in Guid riid, out Guid pClsid);
}
