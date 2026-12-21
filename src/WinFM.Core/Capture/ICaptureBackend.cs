namespace WinFM.Core.Capture;

public interface ICaptureBackend
{
    bool IsMinimized(nint handle);
    CapturedImage? CaptureLive(nint handle);
    CapturedImage? CaptureIcon(nint handle);
}
