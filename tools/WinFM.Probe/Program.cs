using WinFM.Core.Windows;

namespace WinFM.Probe;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 0) return Usage();
        string[] rest = args[1..];
        return args[0] switch
        {
            "windows" => Windows(rest),
            _ => Usage(),
        };
    }

    private static int Usage()
    {
        Console.Error.WriteLine("probe windows [--all]");
        return 2;
    }

    private static int Windows(string[] args)
    {
        bool all = args.Contains("--all");
        var enumerator = new WindowEnumerator();
        foreach (var d in enumerator.EnumerateWithDecisions())
        {
            if (!all && d.Decision.Reason == FilterReason.Invisible) continue;
            var i = d.Info;
            string title = i.Title.Length > 40 ? i.Title[..40] : i.Title;
            Console.WriteLine(
                $"{(d.Decision.Include ? "+" : "-")} 0x{i.Handle:X8} {d.Decision.Reason,-12} cloak={d.Candidate.CloakFlags} cur={Fmt(d.Candidate.OnCurrentDesktop),-5} " +
                $"min={(i.IsMinimized ? 1 : 0)} {i.ProcessName,-20} {i.ClassName,-30} \"{title}\"");
        }
        return 0;
    }

    private static string Fmt(bool? b) => b is null ? "?" : b.Value ? "ja" : "nein";
}
