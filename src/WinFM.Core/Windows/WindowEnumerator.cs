using System.Diagnostics;
using System.Runtime.InteropServices;
using WinFM.Core.Native;

namespace WinFM.Core.Windows;

public sealed record WindowDiagnostic(WindowInfo Info, WindowCandidate Candidate, FilterDecision Decision);

public sealed class WindowEnumerator : IWindowEnumerator
{
    private static readonly Guid CLSID_VirtualDesktopManager = new("aa509086-5ca9-4c25-8f95-589d3c07b48a");

    private readonly IVirtualDesktopManager? _vdm;
    private readonly int _ownPid = Environment.ProcessId;
    private readonly Dictionary<int, string> _processNames = new();

    public bool IncludeOtherDesktops { get; set; }

    public WindowEnumerator()
    {
        try
        {
            var type = Type.GetTypeFromCLSID(CLSID_VirtualDesktopManager);
            _vdm = type is null ? null : (IVirtualDesktopManager?)Activator.CreateInstance(type);
        }
        catch (COMException)
        {
            _vdm = null;
        }
    }

    public IReadOnlyList<WindowInfo> GetSwitchableWindows() =>
        EnumerateWithDecisions().Where(d => d.Decision.Include).Select(d => d.Info).ToList();

    public IReadOnlyList<WindowDiagnostic> EnumerateWithDecisions()
    {
        var handles = EnumerateTopLevelHandles();
        var result = new List<WindowDiagnostic>(handles.Count);
        foreach (var hwnd in handles)
        {
            var (info, candidate) = Describe(hwnd);
            result.Add(new WindowDiagnostic(info, candidate, WindowFilter.Evaluate(candidate, IncludeOtherDesktops)));
        }
        return result;
    }

    private static unsafe List<nint> EnumerateTopLevelHandles()
    {
        var list = new List<nint>();
        var gch = GCHandle.Alloc(list);
        try
        {
            NativeMethods.EnumWindows(&Collect, GCHandle.ToIntPtr(gch));
        }
        finally
        {
            gch.Free();
        }
        return list;
    }

    [UnmanagedCallersOnly]
    private static int Collect(nint hwnd, nint lParam)
    {
        ((List<nint>)GCHandle.FromIntPtr(lParam).Target!).Add(hwnd);
        return 1;
    }

    private (WindowInfo, WindowCandidate) Describe(nint hwnd)
    {
        string title = NativeMethods.GetWindowText(hwnd);
        string cls = NativeMethods.GetClassName(hwnd);
        int exStyle = (int)NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
        bool hasOwner = NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER) != 0;
        NativeMethods.GetWindowThreadProcessId(hwnd, out int pid);
        bool visible = NativeMethods.IsWindowVisible(hwnd);
        int cloak = visible ? NativeMethods.GetCloakFlags(hwnd) : 0;

        Guid? desktopId = null;
        bool? onCurrent = null;
        if (_vdm is not null && visible)
        {
            if (_vdm.GetWindowDesktopId(hwnd, out var id) == 0) desktopId = id;
            if (_vdm.IsWindowOnCurrentVirtualDesktop(hwnd, out bool cur) == 0) onCurrent = cur;
        }

        var r = NativeMethods.GetFrameBounds(hwnd);
        var info = new WindowInfo(
            hwnd, title, pid, ProcessName(pid), cls,
            NativeMethods.IsIconic(hwnd),
            new WindowBounds(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top),
            desktopId,
            OnOtherDesktop: onCurrent == false && desktopId is { } known && known != Guid.Empty);
        var candidate = new WindowCandidate(visible, title, cls, exStyle, hasOwner, pid == _ownPid, cloak, desktopId, onCurrent);
        return (info, candidate);
    }

    private string ProcessName(int pid)
    {
        if (_processNames.TryGetValue(pid, out var name)) return name;
        try
        {
            using var p = Process.GetProcessById(pid);
            name = p.ProcessName;
        }
        catch (ArgumentException)
        {
            name = string.Empty;
        }
        catch (InvalidOperationException)
        {
            name = string.Empty;
        }
        _processNames[pid] = name;
        return name;
    }
}
