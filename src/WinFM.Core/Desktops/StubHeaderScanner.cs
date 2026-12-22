using System.Buffers.Binary;

namespace WinFM.Core.Desktops;

// Finds the CInterfaceStubHeader {IID*, server info*, method count} that MIDL generates into a proxy DLL.
// The count includes the three IUnknown methods.
internal static class StubHeaderScanner
{
    private const int MaxMethods = 256;

    public static int? FindMethodCount(ReadOnlySpan<byte> image, ulong imageBase, Guid iid)
    {
        int? found = null;
        for (int offset = 0; offset + 24 <= image.Length; offset += 8)
        {
            ulong iidOffset = Pointer(image, offset) - imageBase;
            if (iidOffset > (ulong)(image.Length - 16)) continue;
            if (Pointer(image, offset + 8) - imageBase >= (ulong)image.Length) continue;
            if (new Guid(image.Slice((int)iidOffset, 16)) != iid) continue;

            uint count = BinaryPrimitives.ReadUInt32LittleEndian(image[(offset + 16)..]);
            if (count is < 3 or > MaxMethods) continue;
            if (found is not null && found != count) return null;
            found = (int)count;
        }
        return found;
    }

    private static ulong Pointer(ReadOnlySpan<byte> image, int offset) => BinaryPrimitives.ReadUInt64LittleEndian(image[offset..]);
}
