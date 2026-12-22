using System.Runtime.InteropServices;
using WinFM.Core.Logging;

namespace WinFM.Core.Desktops;

// Undocumented shell interfaces, called by vtable slot. The slots are those of the layout with 25 methods
// (Windows 11 24H2 from 26100.1742 on). The older layout has the same IID but 24 methods and different slots,
// so TryCreate compares the method count before anything is called. Use from one thread only.
public sealed unsafe partial class ShellVirtualDesktopService : IVirtualDesktopService
{
    private static readonly Guid CLSID_ImmersiveShell = new("C2F03A33-21F5-47FA-B4BB-156362A2F239");
    private static readonly Guid IID_IServiceProvider = new("6D5140C1-7436-11CE-8034-00AA006009FA");
    private static readonly Guid SID_VirtualDesktopManagerInternal = new("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
    private static readonly Guid IID_IVirtualDesktopManagerInternal = new("53F5CA0B-158F-4124-900C-057158060B27");
    private static readonly Guid IID_IVirtualDesktop = new("3F07F4BE-B107-441A-AF0F-39D82529072C");
    private static readonly Guid IID_IApplicationViewCollection = new("1841C6D7-4F9D-42C0-AF41-8747538F10E5");

    private static readonly (string Name, Guid Iid, int Methods)[] ExpectedLayout =
    [
        ("IVirtualDesktopManagerInternal", IID_IVirtualDesktopManagerInternal, 25),
        ("IVirtualDesktop", IID_IVirtualDesktop, 7),
        ("IApplicationViewCollection", IID_IApplicationViewCollection, 14),
    ];

    private const int QueryService = 3;
    private const int ManagerMoveViewToDesktop = 4;
    private const int ManagerGetCurrentDesktop = 6;
    private const int ManagerGetDesktops = 7;
    private const int ManagerSwitchDesktop = 9;
    private const int ManagerCreateDesktop = 11;
    private const int ManagerRemoveDesktop = 13;
    private const int ManagerFindDesktop = 14;
    private const int ManagerSetDesktopName = 16;
    private const int DesktopGetId = 4;
    private const int DesktopGetName = 5;
    private const int ViewsGetViewForHwnd = 6;
    private const int ArrayGetCount = 3;
    private const int ArrayGetAt = 4;

    private const uint CLSCTX_LOCAL_SERVER = 4;

    private nint _manager;
    private nint _views;

    private ShellVirtualDesktopService()
    {
    }

    // Returns null and the reason when this Windows build is not supported. If the shell is merely not up yet
    // (autostart), the service is returned anyway and connects on first use.
    public static ShellVirtualDesktopService? TryCreate(out string? problem)
    {
        foreach (var (name, iid, expected) in ExpectedLayout)
        {
            int? actual = ProxyInterface.MethodCount(iid);
            if (actual == expected) continue;
            problem = $"{name}: {actual?.ToString() ?? "keine"} Methoden statt {expected} (Windows-Build {Environment.OSVersion.Version.Build})";
            return null;
        }

        var service = new ShellVirtualDesktopService();
        try
        {
            service.Connect();
        }
        catch (COMException ex)
        {
            Log.Error("Virtuelle Desktops: Shell noch nicht erreichbar", ex);
            service.Dispose();
        }
        catch (InvalidOperationException ex)
        {
            service.Dispose();
            problem = ex.Message;
            return null;
        }
        problem = null;
        return service;
    }

    public IReadOnlyList<DesktopInfo> GetDesktops() => WithReconnect(() =>
    {
        var current = CurrentId();
        var result = new List<DesktopInfo>();
        ForEachDesktop((desktop, index) =>
        {
            var id = GetId(desktop);
            string name = GetName(desktop);
            result.Add(new DesktopInfo(id, name.Length > 0 ? name : $"Desktop {index + 1}", id == current));
        });
        return result;
    });

    public void Switch(Guid desktop) => WithReconnect(() =>
    {
        using var target = Find(desktop);
        Check(((delegate* unmanaged<nint, nint, int>)Slot(_manager, ManagerSwitchDesktop))(_manager, target.Pointer));
        return true;
    });

    public Guid Create() => WithReconnect(() =>
    {
        nint created;
        Check(((delegate* unmanaged<nint, nint*, int>)Slot(_manager, ManagerCreateDesktop))(_manager, &created));
        using var desktop = new ComRef(created);
        return GetId(desktop.Pointer);
    });

    public void Remove(Guid desktop) => WithReconnect(() =>
    {
        var ids = GetDesktops().Select(d => d.Id).ToList();
        int index = ids.IndexOf(desktop);
        if (index < 0 || ids.Count < 2) return false;

        using var target = Find(desktop);
        using var fallback = Find(ids[index > 0 ? index - 1 : 1]);
        Check(((delegate* unmanaged<nint, nint, nint, int>)Slot(_manager, ManagerRemoveDesktop))(_manager, target.Pointer, fallback.Pointer));
        return true;
    });

    public void Rename(Guid desktop, string name) => WithReconnect(() =>
    {
        using var target = Find(desktop);
        Check(WindowsCreateString(name, (uint)name.Length, out nint text));
        try
        {
            Check(((delegate* unmanaged<nint, nint, nint, int>)Slot(_manager, ManagerSetDesktopName))(_manager, target.Pointer, text));
        }
        finally
        {
            WindowsDeleteString(text);
        }
        return true;
    });

    public void MoveWindow(nint hwnd, Guid desktop) => WithReconnect(() =>
    {
        nint viewPointer;
        Check(((delegate* unmanaged<nint, nint, nint*, int>)Slot(_views, ViewsGetViewForHwnd))(_views, hwnd, &viewPointer));
        using var view = new ComRef(viewPointer);
        using var target = Find(desktop);
        Check(((delegate* unmanaged<nint, nint, nint, int>)Slot(_manager, ManagerMoveViewToDesktop))(_manager, view.Pointer, target.Pointer));
        return true;
    });

    public void Dispose()
    {
        if (_manager != 0) Marshal.Release(_manager);
        if (_views != 0) Marshal.Release(_views);
        _manager = _views = 0;
    }

    private void Connect()
    {
        Check(CoCreateInstance(in CLSID_ImmersiveShell, 0, CLSCTX_LOCAL_SERVER, in IID_IServiceProvider, out nint shell));
        using var provider = new ComRef(shell);
        _manager = Query(provider.Pointer, SID_VirtualDesktopManagerInternal, IID_IVirtualDesktopManagerInternal);
        _views = Query(provider.Pointer, IID_IApplicationViewCollection, IID_IApplicationViewCollection);
        SelfTest();
    }

    private static nint Query(nint provider, Guid service, Guid iid)
    {
        nint result;
        Check(((delegate* unmanaged<nint, Guid*, Guid*, nint*, int>)Slot(provider, QueryService))(provider, &service, &iid, &result));
        return result;
    }

    // Read-only calls whose results must agree with each other; a shifted slot would not survive this.
    private void SelfTest()
    {
        var current = CurrentId();
        var desktops = GetDesktops();
        using var found = Find(current);
        if (desktops.Count(d => d.IsCurrent) != 1 || GetId(found.Pointer) != current)
            throw new InvalidOperationException("Selbsttest der virtuellen Desktops fehlgeschlagen");
    }

    // The shell objects die with explorer.exe; connect again once it is back.
    private T WithReconnect<T>(Func<T> call)
    {
        try
        {
            if (_manager == 0) Connect();
            return call();
        }
        catch (COMException ex) when (IsDisconnected(ex.HResult))
        {
            Log.Info($"Verbindung zur Shell verloren (0x{ex.HResult:X8}), verbinde neu.");
            Dispose();
            Connect();
            return call();
        }
    }

    private static bool IsDisconnected(int hr) => (uint)hr is
        0x800706BA or // RPC_S_SERVER_UNAVAILABLE
        0x800706BE or // RPC_S_CALL_FAILED
        0x80010108 or // RPC_E_DISCONNECTED
        0x80010007;   // RPC_E_SERVER_DIED

    private Guid CurrentId()
    {
        nint pointer;
        Check(((delegate* unmanaged<nint, nint*, int>)Slot(_manager, ManagerGetCurrentDesktop))(_manager, &pointer));
        using var desktop = new ComRef(pointer);
        return GetId(desktop.Pointer);
    }

    private ComRef Find(Guid id)
    {
        nint pointer;
        Check(((delegate* unmanaged<nint, Guid*, nint*, int>)Slot(_manager, ManagerFindDesktop))(_manager, &id, &pointer));
        return new ComRef(pointer);
    }

    private void ForEachDesktop(Action<nint, int> action)
    {
        nint arrayPointer;
        Check(((delegate* unmanaged<nint, nint*, int>)Slot(_manager, ManagerGetDesktops))(_manager, &arrayPointer));
        using var array = new ComRef(arrayPointer);
        uint count;
        Check(((delegate* unmanaged<nint, uint*, int>)Slot(array.Pointer, ArrayGetCount))(array.Pointer, &count));
        for (uint i = 0; i < count; i++)
        {
            Guid iid = IID_IVirtualDesktop;
            nint pointer;
            Check(((delegate* unmanaged<nint, uint, Guid*, nint*, int>)Slot(array.Pointer, ArrayGetAt))(array.Pointer, i, &iid, &pointer));
            using var desktop = new ComRef(pointer);
            action(desktop.Pointer, (int)i);
        }
    }

    private static Guid GetId(nint desktop)
    {
        Guid id;
        Check(((delegate* unmanaged<nint, Guid*, int>)Slot(desktop, DesktopGetId))(desktop, &id));
        return id;
    }

    private static string GetName(nint desktop)
    {
        nint name;
        Check(((delegate* unmanaged<nint, nint*, int>)Slot(desktop, DesktopGetName))(desktop, &name));
        try
        {
            char* text = WindowsGetStringRawBuffer(name, out uint length);
            return new string(text, 0, (int)length);
        }
        finally
        {
            WindowsDeleteString(name);
        }
    }

    private static void* Slot(nint obj, int index) => (*(void***)obj)[index];

    private static void Check(int hr)
    {
        if (hr < 0) throw new COMException($"Virtuelle Desktops: HRESULT 0x{hr:X8}", hr);
    }

    private readonly struct ComRef(nint pointer) : IDisposable
    {
        public nint Pointer { get; } = pointer != 0 ? pointer : throw new COMException("Die Shell lieferte kein Objekt.", unchecked((int)0x80004003));

        public void Dispose() => Marshal.Release(Pointer);
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid rclsid, nint outer, uint context, in Guid riid, out nint result);

    [LibraryImport("combase.dll")]
    private static partial char* WindowsGetStringRawBuffer(nint hstring, out uint length);

    [LibraryImport("combase.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int WindowsCreateString(string source, uint length, out nint hstring);

    [LibraryImport("combase.dll")]
    private static partial int WindowsDeleteString(nint hstring);
}
