namespace WinFM.Core.Capture;

public sealed class CapturedImage(int width, int height, byte[] bgraPixels)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public int Stride => Width * 4;
    public byte[] Pixels { get; } = bgraPixels;
}
