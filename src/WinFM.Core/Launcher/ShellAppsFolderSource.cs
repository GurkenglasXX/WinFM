using System.Runtime.InteropServices;

namespace WinFM.Core.Launcher;

// Same list as "All apps" in the start menu: Win32 shortcuts and packaged apps.
// Path of an item is its parsing name, which `explorer shell:AppsFolder\<id>` can launch.
public sealed class ShellAppsFolderSource : IAppSource
{
    public IReadOnlyList<AppEntry> GetApps()
    {
        List<AppEntry> result = [];
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { result = Load(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw new InvalidOperationException("shell:AppsFolder konnte nicht gelesen werden.", error);
        return result;
    }

    private static List<AppEntry> Load()
    {
        var type = Type.GetTypeFromProgID("Shell.Application") ?? throw new InvalidOperationException("Shell.Application fehlt.");
        dynamic shell = Activator.CreateInstance(type)!;
        try
        {
            dynamic items = shell.NameSpace("shell:AppsFolder").Items();
            int count = items.Count;
            var list = new List<AppEntry>(count);
            for (int i = 0; i < count; i++)
            {
                dynamic item = items.Item(i);
                string name = item.Name;
                string id = item.Path;
                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(id))
                    list.Add(new AppEntry(name, id));
            }
            return list;
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }
    }
}
