using System.Runtime.InteropServices;
using static WinFM.Core.Native.NativeMethods;

namespace WinFM.Core.Capture;

/// <summary>Muss auf einem Thread mit Message-Loop erzeugt werden (WINEVENT_OUTOFCONTEXT).</summary>
public sealed unsafe class ForegroundTracker : IDisposable
{
    private static ForegroundTracker? _instance;
    private nint _hook;

    public event Action<nint>? ForegroundChanged;

    public ForegroundTracker()
    {
        if (_instance is not null) throw new InvalidOperationException("Nur ein ForegroundTracker pro Prozess.");
        _instance = this;
        _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, &OnEvent, 0, 0, WINEVENT_OUTOFCONTEXT);
    }

    [UnmanagedCallersOnly]
    private static void OnEvent(nint hook, uint ev, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (idObject == 0) _instance?.ForegroundChanged?.Invoke(hwnd);
    }

    public void Dispose()
    {
        if (_hook != 0) UnhookWinEvent(_hook);
        _hook = 0;
        if (_instance == this) _instance = null;
    }
}
