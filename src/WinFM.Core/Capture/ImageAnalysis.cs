namespace WinFM.Core.Capture;

public static class ImageAnalysis
{
    private const int DarkThreshold = 16;
    private const double BlankRatio = 0.99;

    public static bool IsBlank(CapturedImage image)
    {
        int total = image.Width * image.Height;
        if (total == 0) return true;

        int step = Math.Max(1, total / 4096);
        int samples = 0, dark = 0;
        var px = image.Pixels;
        for (int i = 0; i < total; i += step)
        {
            int o = i * 4;
            samples++;
            if (px[o] < DarkThreshold && px[o + 1] < DarkThreshold && px[o + 2] < DarkThreshold) dark++;
        }
        return dark >= samples * BlankRatio;
    }
}
