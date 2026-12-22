using System.Buffers.Binary;
using WinFM.Core.Desktops;

namespace WinFM.Tests;

public class StubHeaderScannerTests
{
    private const ulong Base = 0x7FF0_0000_0000;
    private static readonly Guid Iid = new("53F5CA0B-158F-4124-900C-057158060B27");

    // IID at 0x40, stub header {iid*, serverInfo*, count} at 0x80.
    private static byte[] Image(uint count, ulong serverInfo = Base + 0x10)
    {
        var image = new byte[0x100];
        Iid.ToByteArray().CopyTo(image, 0x40);
        WriteHeader(image, 0x80, count, serverInfo);
        return image;
    }

    private static void WriteHeader(byte[] image, int offset, uint count, ulong serverInfo = Base + 0x10)
    {
        BinaryPrimitives.WriteUInt64LittleEndian(image.AsSpan(offset), Base + 0x40);
        BinaryPrimitives.WriteUInt64LittleEndian(image.AsSpan(offset + 8), serverInfo);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(offset + 16), count);
    }

    [Fact]
    public void FindsMethodCount() => Assert.Equal(25, StubHeaderScanner.FindMethodCount(Image(25), Base, Iid));

    [Fact]
    public void UnknownInterface_GivesNull() => Assert.Null(StubHeaderScanner.FindMethodCount(Image(25), Base, Guid.NewGuid()));

    [Fact]
    public void ServerInfoOutsideImage_IsNotAHeader() =>
        Assert.Null(StubHeaderScanner.FindMethodCount(Image(25, serverInfo: 0x1234), Base, Iid));

    [Fact]
    public void ImplausibleCount_IsNotAHeader() => Assert.Null(StubHeaderScanner.FindMethodCount(Image(0x10010), Base, Iid));

    [Fact]
    public void ContradictingHeaders_GiveNull()
    {
        var image = Image(25);
        WriteHeader(image, 0xC0, 24);

        Assert.Null(StubHeaderScanner.FindMethodCount(image, Base, Iid));
    }
}
