namespace WinFM.Core.Capture;

public enum CaptureSource { Live, Cache, Icon, None }

public sealed record CaptureResult(CaptureSource Source, CapturedImage? Image);
