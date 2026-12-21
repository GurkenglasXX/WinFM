namespace WinFM.Core.Capture;

public interface IWindowCapture
{
    CaptureResult Capture(nint handle);
}
